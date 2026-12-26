using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using static DigitalHuman.StudioColors;

namespace DigitalHuman
{
    public sealed partial class StudioPanel
    {
        [Serializable] sealed class Query
        {
            public int avatar;
            public bool read;
            public string[] turns;
        }
        [Serializable] sealed class Recording { public string audio; }
        [Serializable] sealed class Result
        {
            public int rate;
            public string reply, citation;
            public bool verified;
            public string transcript;
            public string audio;
            public string error;
        }

        readonly List<string> conversation = new List<string>();
        RectTransform dialog, history;
        ScrollRect scroll;
        InputField composer;
        Text transcript, heading, info, submit;
        Task<string> pending;
        string question;
        int identity = -1;
        bool automatic, reading=true, acquiring, capturing, decoding;
        float deadline;
        Text record, readButton, autoButton;

        [Serializable] sealed class Narration { public string narrate; }
        string lastAudio;
        int lastRate;
        bool deferred, replaying;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        string serviceFolder;
        System.Diagnostics.Process ownedService;
        readonly object serviceLock = new object();
        bool quitting;

#endif
        void OnDestroy()
        {
            request?.Cancel();
            request?.Dispose();
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            lock(serviceLock)
            {
                quitting=true;
                if(ownedService==null)return;
                try { if(!ownedService.HasExited)ownedService.Kill(); }
                catch(InvalidOperationException) {}
                finally { ownedService.Dispose(); }
            }
#endif
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        TcpClient ConnectVoice()
        {
            for(int i=0;i<32;i++)
            {
                var client=new TcpClient();
                try { client.Connect("127.0.0.1",18642); return client; }
                catch(SocketException) { client.Close(); }
                lock(serviceLock)
                {
                    if(quitting)throw new IOException();
                    if(i==0 && (ownedService==null || ownedService.HasExited))
                    {
                        ownedService?.Dispose();
                        var start=new System.Diagnostics.ProcessStartInfo("python.exe","-u dialogue.py"){
                            WorkingDirectory=serviceFolder, UseShellExecute=false, CreateNoWindow=true
                        };
                        ownedService=System.Diagnostics.Process.Start(start);
                    }
                    if(ownedService!=null && ownedService.HasExited && i>2)break;
                }
                System.Threading.Thread.Sleep(150);
            }
            throw new IOException();
        }

#endif
        void Replay()
        {
            if(capturing || acquiring || pending!=null)return;
            studio.Silence();
            deferred=false;
            if(!string.IsNullOrEmpty(lastAudio)){PlayReply();return;}
            var text=conversation.Count==0 ? Greeting() : conversation[conversation.Count-1];
            string payload=JsonUtility.ToJson(new Narration{narrate=text.Substring(0,Math.Min(320,text.Length))});
            replaying=true;
            composer.interactable=false;
            info.text="正在准备本地朗读…";
            pending=Task.Run(()=>RequestReply(payload));
        }

        void PlayReply()
        {
            if(!Application.isFocused){deferred=true;info.text="切回工作室后朗读";return;}
            deferred=false;
            try
            {
                studio.Speak(lastAudio,lastRate);
                info.text="正在朗读，点击「停止朗读」可中断";
            }
            catch(Exception)
            {
                lastAudio=null;
                info.text="音频播放失败，请点「重播」重试";
            }
        }
        void BuildDialogue()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using(var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using(var activity=unity.GetStatic<AndroidJavaObject>("currentActivity"))
            using(var chat=new AndroidJavaClass("com.prismstudio.MobileChat"))
                chat.CallStatic("init",activity);
#endif
            dialog = Box("Dialogue",846,34,410,548);
            Fill(dialog,Hex("0A192A")).raycastTarget=true;
            heading = Label("",16,7,190,54,18,Accent,dialog);
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
#if UNITY_EDITOR
            serviceFolder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Tools"));
#else
            serviceFolder=Path.GetFullPath(Path.Combine(Application.dataPath,"../VoiceService"));
#endif
#endif
            Choice("重播",204,8,88,Replay,()=>replaying,dialog);
            Choice("清空",300,8,94,ClearDialogue,()=>false,dialog);
            var viewport = Box("Messages",16,75,378,234,dialog);
            Fill(viewport,Hex("102536")).raycastTarget=true;
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal=false;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            scroll.viewport=viewport;
            history=Box("Content",0,0,378,234,viewport);
            scroll.content=history;
            transcript=Label("",14,10,350,278,19,Color.white,history);
            transcript.alignment=TextAnchor.UpperLeft;
            transcript.verticalOverflow=VerticalWrapMode.Overflow;
            info=Label("",16,311,380,49,16,Muted,dialog);
            record=Choice("说话",16,365,110,Voice,()=>capturing,dialog);
            autoButton=Choice("",134,365,128,()=>{
                if(pending==null && !capturing)automatic=!automatic;
            },()=>automatic,dialog);
            readButton=Choice("",270,365,124,()=>{
                if(studio.Speaking)studio.Silence(); else reading=!reading;
            },()=>reading,dialog);
            var field=Box("Question",16,429,270,54,dialog);
            var paper=Fill(field,Color.white);
            paper.raycastTarget=true;
            var draft=Label("",10,0,250,54,19,Dark,field);
            var hint=Label("输入问题",10,0,250,54,18,Hex("537082"),field);
            composer=field.gameObject.AddComponent<InputField>();
            composer.targetGraphic=paper;
            composer.textComponent=draft;
            composer.placeholder=hint;
            composer.characterLimit=500;
            composer.lineType=InputField.LineType.SingleLine;
            composer.onEndEdit.AddListener(_=>{
                if(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter)) SendQuestion();
            });
            submit=Choice("发送",296,429,98,SendQuestion,()=>pending==null,dialog);
            BuildExpertControls();
            dialog.gameObject.SetActive(false);
            var toggle=Choice("智能对话",1052,598,180,()=>{
                if(dialog.gameObject.activeSelf)
                {
                    deferred=false;
                    CancelRecording();
                    studio.Silence();
                    studio.VoiceDialogue=false;
                }
                dialog.gameObject.SetActive(!dialog.gameObject.activeSelf);
            },()=>dialog.gameObject.activeSelf);
            refresh.Add(()=>toggle.text=dialog.gameObject.activeSelf?"收起对话":"智能对话");
            ClearDialogue();
        }

        void ClearDialogue()
        {
            CancelRecording();
            studio.Silence();
            decoding=false;
            identity=studio.avatar;
            ResetKnowledge();
            conversation.Clear();
            // An already submitted turn may finish on the server. Never attach it to a new persona.
            pending=null;
            question=null;
            composer.text="";
            composer.interactable=true;
            submit.text="发送";
            lastAudio=null;
            deferred=replaying=false;
            info.text=expert?"问题和相关片段发给 DeepSeek，切换会清空记录":"自由聊不查询资料，切换会清空记录";
            RepaintChat();
        }

        void RepaintChat()
        {
            var content=new StringBuilder();
            string name=PortraitLibrary.Names[identity];
            if(conversation.Count==0 && question==null)
                content.Append(Welcome());
            for(int i=0;i<conversation.Count;i++)
            {
                content.Append(i%2==0?"我  ·  ":name+"  ·  ").Append(conversation[i]);
                if(i%2==1)content.Append(references[i/2]);
                content.Append("\n\n");
            }
            if(question!=null)content.Append("我  ·  ").Append(question).Append("\n\n正在思考…");
            transcript.text=content.ToString().TrimEnd();
            float height=Mathf.Max(214,transcript.preferredHeight+6);
            transcript.rectTransform.sizeDelta=new Vector2(350,height);
            history.sizeDelta=new Vector2(378,height+20);
            scroll.StopMovement();
            history.anchoredPosition=new Vector2(0,height-214);
        }

        void SendQuestion()
        {
            if(acquiring || capturing || pending!=null || identity!=studio.avatar)return;
            string text=composer.text.Trim();
            if(text.Length==0){info.text="请先输入问题";return;}
            studio.Silence();
            deferred=false;
            question=text;
            composer.text="";
            composer.interactable=false;
            info.text=expert?"正在查询"+Profile.Subject+"资料…":"正在等待回复";
            submit.text="等待中";
            RepaintChat();
            if(expert){AskKnowledge(text);return;}
            var turns=new List<string>(conversation){text};
            string payload=JsonUtility.ToJson(new Query{avatar=identity,read=reading,turns=turns.ToArray()});
            pending=Task.Run(()=>RequestReply(payload));
        }

        string RequestReply(string payload)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            AndroidJNI.AttachCurrentThread();
            try
            {
                using var chat=new AndroidJavaClass("com.prismstudio.MobileChat");
                return chat.CallStatic<string>("run",payload);
            }
            finally { AndroidJNI.DetachCurrentThread(); }
#else
            try
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                using var client=ConnectVoice();
#else
                using var client=new TcpClient("127.0.0.1",18642);
#endif
                client.ReceiveTimeout=80000;
                client.SendTimeout=5000;
                using var stream=client.GetStream();
                byte[] buffer=Encoding.UTF8.GetBytes(payload+"\n");
                stream.Write(buffer,0,buffer.Length);
                using var reader=new StreamReader(stream,Encoding.UTF8);
                var line=new StringBuilder();
                var chunk=new char[8192];
                while(line.Length<10000000)
                {
                    int count=reader.Read(chunk,0,chunk.Length);
                    if(count==0)break;
                    int end=Array.IndexOf(chunk,'\n',0,count);
                    line.Append(chunk,0,end<0?count:end);
                    if(end>=0)return line.ToString();
                }
            }
            catch(IOException){}
            catch(SocketException){}
            return null;
#endif
        }

        void CancelRecording()
        {
            if(capturing)studio.EndVoice(true);
            capturing=false;
            if(acquiring && !studio.Requesting)
            {
                if(studio.Listening)studio.ToggleMic();
                acquiring=false;
            }
            composer.interactable=pending==null;
        }

        void Voice()
        {
            if(pending!=null || acquiring || identity!=studio.avatar)return;
            if(capturing)
            {
                string audio=studio.EndVoice(false);
                capturing=false;
                if(audio==null)
                {
                    composer.interactable=true;
                    info.text="录音太短或已中断，请重试";
                    return;
                }
                decoding=true;
                string payload=JsonUtility.ToJson(new Recording{audio=audio});
                pending=Task.Run(()=>RequestReply(payload));
                info.text="正在本地识别语音…";
                return;
            }
            if(!string.IsNullOrWhiteSpace(composer.text)){info.text="请先发送或删掉草稿";return;}
            studio.Silence();
            if(studio.Requesting)return;
            studio.VoiceDialogue=true;
            if(studio.Listening)StartRecording(false);
            else
            {
                acquiring=true;
                studio.ToggleMic();
            }
        }
        void StartRecording(bool temporary)
        {
            studio.BeginVoice(temporary);
            capturing=studio.Recording;
            deadline=Time.unscaledTime+20;
            composer.interactable=!capturing;
            if(!capturing){studio.VoiceDialogue=false;info.text="未打开麦克风，请检查权限";}
        }
        void UpdateDialogue()
        {
            if(identity!=studio.avatar)ResetExpert();
            if(acquiring && !studio.Requesting)
            {
                if(!dialog.gameObject.activeSelf)CancelRecording();
                else { acquiring=false; StartRecording(true); }
            }
            if(capturing)
            {
                int left=Mathf.CeilToInt(deadline-Time.unscaledTime);
                info.text="正在录音，还可说 "+left+" 秒。说完点「结束」";
                if(!studio.Recording || left<=0)Voice();
            }
            record.text=capturing?"结束":decoding?"识别中":"说话";
            autoButton.text=automatic?"自动发送":"先确认";
            readButton.text=studio.Speaking?"停止朗读":reading?"朗读开":"朗读关";
            if(deferred && Application.isFocused && dialog.gameObject.activeSelf)
            {
                if(reading && !capturing && pending==null)PlayReply();
                else deferred=false;
            }
            if(!studio.Speaking && info.text.StartsWith("正在朗读，",StringComparison.Ordinal))
                info.text="点击「重播」可再次朗读";
            if(pending==null || !pending.IsCompleted)return;
            request?.Dispose();
            request=null;
            Result response=null;
            try
            {
                string json=pending.GetAwaiter().GetResult();
                if(!string.IsNullOrEmpty(json))response=JsonUtility.FromJson<Result>(json);
            }
            catch(Exception){response=null;}
            pending=null;
            submit.text="发送";
            composer.interactable=true;
            if(replaying)
            {
                replaying=false;
                lastAudio=response?.audio;
                lastRate=response?.rate ?? 16000;
                if(string.IsNullOrEmpty(lastAudio))info.text=response?.error ?? "本地朗读未启动，请检查 Python 和语音服务";
                else if(dialog.gameObject.activeSelf)PlayReply();
                return;
            }
            if(decoding)
            {
                decoding=false;
                composer.text=response?.transcript ?? "";
                info.text=response?.error ?? (composer.text.Length>0?"请确认文字后发送":"请检查本地语音服务");
                if(automatic && Application.isFocused && dialog.gameObject.activeSelf && composer.text.Length>0)SendQuestion();
                return;
            }
            if(string.IsNullOrWhiteSpace(response?.reply))
            {
                composer.text=question;
                info.text=response?.error ?? "请求失败，请检查网络或对话服务";
            }
            else
            {
                conversation.Add(question);
                conversation.Add(response.reply);
                references.Add(response.citation ?? "");
                if(conversation.Count>12){conversation.RemoveRange(0,2);references.RemoveAt(0);}
                previousQuestion=response.verified ? question : null;
                follow=false;
                info.text="拖动可查看历史消息，切换形象会清空对话";
                studio.Acknowledge();
                lastAudio=response.audio;
                lastRate=response.rate;
                if(dialog.gameObject.activeSelf && reading)
                {
                    if(expert)Replay();
                    else if(string.IsNullOrEmpty(lastAudio))info.text="未收到语音，请点击「重播」";
                    else PlayReply();
                }
                if(!string.IsNullOrEmpty(response.error))info.text=response.error;
            }
            question=null;
            RepaintChat();
        }
    }
}
