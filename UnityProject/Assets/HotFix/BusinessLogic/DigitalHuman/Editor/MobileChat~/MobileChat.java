package com.prismstudio;

import android.content.Context;
import android.speech.tts.*;
import android.util.Base64;
import java.io.*;
import java.nio.file.*;
import java.util.*;
import java.util.concurrent.*;
import org.json.*;

public final class MobileChat {
    private static Context app;
    private static TextToSpeech speaker;
    private static volatile boolean ready;
    public static synchronized void init(Context context) {
        if(app!=null)return;
        app=context.getApplicationContext();
        new android.os.Handler(android.os.Looper.getMainLooper()).post(()->{
            speaker=new TextToSpeech(app,status->{
                if(status==TextToSpeech.SUCCESS)
                    ready=speaker.setLanguage(Locale.SIMPLIFIED_CHINESE)>=0;
            });
        });
    }
    public static String run(String payload){
        try {
            JSONObject q=new JSONObject(payload);
            if(q.has("audio"))return transcribe(q.getString("audio")).toString();
            if(q.has("narrate")){
                String text=q.getString("narrate");
                if(text.isEmpty() || text.length()>320)return error("朗读内容无效");
                JSONObject result=new JSONObject();
                try{render(text,result);}
                catch(Exception e){return error("请检查手机系统中文语音包");}
                return result.toString();
            }
            return error("仅支持本机语音处理");
        }catch(Exception e){return error("语音处理失败，请重试");}
    }

    private static String error(String text){return "{\"error\":\""+text+"\"}";}
    private static synchronized void render(String text,JSONObject out)throws Exception{
        if(!ready)throw new IOException();
        File temp=File.createTempFile("reply",".wav",app.getCacheDir());
        CountDownLatch latch=new CountDownLatch(1);
        String token=UUID.randomUUID().toString();
        try{
            speaker.setOnUtteranceProgressListener(new UtteranceProgressListener(){
                public void onStart(String id){}
                public void onDone(String id){if(token.equals(id))latch.countDown();}
                public void onError(String id){if(token.equals(id))latch.countDown();}
            });
            if(speaker.synthesizeToFile(text,new android.os.Bundle(),temp,token)!=TextToSpeech.SUCCESS
                || !latch.await(25,TimeUnit.SECONDS))throw new IOException();
            byte[] wav=Files.readAllBytes(temp.toPath());
            if(wav.length<=44 || wav[0]!='R' || wav[22]!=1 || wav[34]!=16)throw new IOException();
            out.put("rate",(wav[24]&255)+((wav[25]&255)<<8));
            out.put("audio",Base64.encodeToString(wav,44,wav.length-44,Base64.NO_WRAP));
        }finally{temp.delete();}
    }

    private static native String decode(String path,byte[] pcm);
    private static synchronized JSONObject transcribe(String encoded)throws JSONException {
        try {
            System.loadLibrary("prismvoice");
            Path root=new File(app.getNoBackupFilesDir(),"mandarin022").toPath();
            Path done=root.resolve(".done");
            if(!Files.exists(done)){
                try(java.util.zip.ZipInputStream zip=new java.util.zip.ZipInputStream(app.getAssets().open("prism-cn.zip"))){
                    for(java.util.zip.ZipEntry entry;(entry=zip.getNextEntry())!=null;){
                        if(entry.isDirectory())continue;
                        String name=entry.getName();
                        Path dest=root.resolve(name.substring(name.indexOf('/')+1)).normalize();
                        if(!dest.startsWith(root))throw new IOException();
                        Files.createDirectories(dest.getParent());
                        Files.copy(zip,dest,StandardCopyOption.REPLACE_EXISTING);
                    }
                }
                Files.createFile(done);
            }
            String answer=decode(root.toString(),Base64.decode(encoded,Base64.DEFAULT));
            String text=new JSONObject(answer).optString("text").replace(" ","").trim();
            if(!text.isEmpty())return new JSONObject().put("transcript",text);
            return new JSONObject().put("error","未识别到语音，请再说一次");
        }catch(Exception|LinkageError ex){return new JSONObject().put("error","手机离线识别初始化失败");}
    }
}
