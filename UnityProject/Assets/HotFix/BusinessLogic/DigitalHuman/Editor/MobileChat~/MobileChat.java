package com.prismstudio;

import android.content.Context;
import android.security.keystore.*;
import android.speech.tts.*;
import android.util.Base64;
import java.io.*;
import java.net.*;
import java.nio.file.*;
import java.security.*;
import java.security.spec.*;
import java.util.*;
import java.util.concurrent.*;
import javax.crypto.*;
import javax.crypto.spec.*;
import javax.net.ssl.HttpsURLConnection;
import org.json.*;

public final class MobileChat {
    private static final String ALIAS="PrismDialogueV1";
    private static Context app;
    private static TextToSpeech speaker;
    private static volatile boolean ready;
    private static final String[] names={"霜白","赤铜","靛蓝"};
    private static final String[] styles={"温和细致","简洁务实","活泼有创意"};

    public static synchronized void init(Context context) {
        if(app!=null)return;
        app=context.getApplicationContext();
        new Thread(()->{try{keyStore();}catch(Exception ignored){}}).start();
        new android.os.Handler(android.os.Looper.getMainLooper()).post(()->{
            speaker=new TextToSpeech(app,status->{
                if(status==TextToSpeech.SUCCESS)
                    ready=speaker.setLanguage(Locale.SIMPLIFIED_CHINESE)>=0;
            });
        });
    }
    private static synchronized KeyStore keyStore() throws Exception {
        KeyStore ks=KeyStore.getInstance("AndroidKeyStore");
        ks.load(null);
        if(!ks.containsAlias(ALIAS)){
            KeyPairGenerator gen=KeyPairGenerator.getInstance("RSA","AndroidKeyStore");
            gen.initialize(new KeyGenParameterSpec.Builder(ALIAS,KeyProperties.PURPOSE_DECRYPT)
                .setKeySize(2048).setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_RSA_OAEP)
                .setDigests(KeyProperties.DIGEST_SHA256,KeyProperties.DIGEST_SHA1).build());
            gen.generateKeyPair();
        }
        Files.write(new File(app.getExternalFilesDir(null),"import.pub").toPath(),
                    ks.getCertificate(ALIAS).getPublicKey().getEncoded());
        return ks;
    }
    private static String decrypt(KeyStore ks,byte[] blob)throws Exception {
        Cipher c=Cipher.getInstance("RSA/ECB/OAEPWithSHA-256AndMGF1Padding");
        c.init(Cipher.DECRYPT_MODE,ks.getKey(ALIAS,null),
            new OAEPParameterSpec("SHA-256","MGF1",MGF1ParameterSpec.SHA1,PSource.PSpecified.DEFAULT));
        return new String(c.doFinal(blob),"UTF-8").trim();
    }
    private static synchronized String apiKey() throws Exception {
        KeyStore ks=keyStore();
        Path incoming=new File(app.getExternalFilesDir(null),"import.bin").toPath();
        Path saved=new File(app.getNoBackupFilesDir(),"chat.key").toPath();
        if(Files.exists(incoming)){
            byte[] blob=Files.readAllBytes(incoming);
            String key=decrypt(ks,blob);
            if(!key.startsWith("sk-"))throw new IOException();
            Files.write(saved,blob);
            Files.delete(incoming);
            return key;
        }
        return decrypt(ks,Files.readAllBytes(saved));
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
            String key;
            try {key=apiKey();}catch(Exception e){return error("请先从电脑导入密钥");}
            int id=q.getInt("avatar");
            JSONArray turns=q.getJSONArray("turns"),messages=new JSONArray();
            messages.put(new JSONObject().put("role","system").put("content",
                "你是棱镜工作室的数字人助手"+names[id]+"，说话"+styles[id]+"。默认用中文纯文本，通常不超过120字。只收到文字，不声称能看到或听到用户。"));
            for(int i=0;i<turns.length();i++)
                messages.put(new JSONObject().put("role",i%2==0?"user":"assistant").put("content",turns.getString(i)));
            JSONObject body=new JSONObject().put("model","deepseek-flash").put("messages",messages)
                .put("max_tokens",480).put("thinking",new JSONObject().put("type","disabled"));
            HttpsURLConnection con=(HttpsURLConnection)new URL("https://api.deepseek.com/chat/completions").openConnection();
            String answer;
            try {
                con.setInstanceFollowRedirects(false);
                con.setConnectTimeout(12000);con.setReadTimeout(40000);
                con.setRequestMethod("POST");con.setDoOutput(true);
                con.setRequestProperty("Authorization","Bearer "+key);
                con.setRequestProperty("Content-Type","application/json");
                try(OutputStream out=con.getOutputStream()){out.write(body.toString().getBytes("UTF-8"));}
                int status=con.getResponseCode();
                if(status!=200)return error("DeepSeek 请求失败 "+status);
                StringBuilder data=new StringBuilder();
                try(BufferedReader in=new BufferedReader(new InputStreamReader(con.getInputStream(),"UTF-8"))){
                    for(String line;(line=in.readLine())!=null;)data.append(line);
                }
                answer=new JSONObject(data.toString()).getJSONArray("choices").getJSONObject(0)
                    .getJSONObject("message").getString("content").trim();
            }finally{con.disconnect();}
            if(answer.isEmpty())return error("回复为空，请重试");
            JSONObject result=new JSONObject().put("reply",answer);
            if(q.optBoolean("read")){
                try{render(answer.substring(0,Math.min(320,answer.length())),result);}
                catch(Exception e){result.put("error","请检查手机系统中文语音包");}
            }
            return result.toString();
        }catch(Exception e){return error("无法连接服务，请检查手机网络");}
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
