using System;
using System.Collections.Generic;
using System.IO;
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
            public string[] turns;
        }
        [Serializable] sealed class Recording { public string audio; }
        [Serializable] sealed class Result
        {
            public int rate;
            public string reply, citation;
            public bool verified;
            public string transcript, @base;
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
        WindowsSpeech windowsSpeech;
#endif
        void OnDestroy()
        {
            CancelRequest();
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            windowsSpeech?.Dispose();
#endif
        }

        void Replay()
        {
            if(capturing || acquiring || pending!=null)return;
            studio.Silence();
            deferred=false;
            if(!string.IsNullOrEmpty(lastAudio)){PlayReply();return;}
            var text=conversation.Count==0 ? Greeting() : conversation[conversation.Count-1];
            int end=Math.Min(320,text.Length);
            if(end>0 && char.IsHighSurrogate(text[end-1]))end--;
            string spoken=text.Substring(0,end);
            replaying=true;
            composer.interactable=false;
            info.text="正在准备本地朗读…";
            pending=Task.Run(()=>LocalVoice(spoken,null));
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
            windowsSpeech=new WindowsSpeech(Path.GetFullPath(Path.Combine(Application.dataPath,"../../Tools/WindowsVoice")),
                Path.GetFullPath(Path.Combine(Application.dataPath,"../../Models")));
#else
            var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../VoiceService"));
            windowsSpeech=new WindowsSpeech(folder,folder);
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
                if(studio.Speaking)studio.Silence();
                else if(replaying)
                {
                    pending=null;
                    replaying=false;
                    composer.interactable=true;
                    info.text="已取消朗读";
                }
                else reading=!reading;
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
            info.text=expert?"问题和相关片段发给 DeepSeek，切换会清空记录":"自由聊经服务器转发，不查资料";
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
            string payload=JsonUtility.ToJson(new Query{avatar=identity,turns=turns.ToArray()});
            request=new System.Threading.CancellationTokenSource();
            pending=FetchAnswer(payload,null,request.Token);
        }

        string LocalVoice(string text, string audio)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            string payload=audio==null ? JsonUtility.ToJson(new Narration{narrate=text})
                                       : JsonUtility.ToJson(new Recording{audio=audio});
            AndroidJNI.AttachCurrentThread();
            try
            {
                using var chat=new AndroidJavaClass("com.prismstudio.MobileChat");
                return chat.CallStatic<string>("run",payload);
            }
            finally { AndroidJNI.DetachCurrentThread(); }
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try
            {
                if(audio!=null)
                    return JsonUtility.ToJson(new Result{transcript=windowsSpeech.Recognize(Convert.FromBase64String(audio))});
                return JsonUtility.ToJson(new Result{audio=Convert.ToBase64String(WindowsNarrator.Synthesize(text)),rate=16000});
            }
            catch(InvalidOperationException e){return Error(e.Message);}
            catch(Exception e)
            {
                Debug.LogWarning($"Windows voice: {e.GetType().Name} 0x{e.HResult:X8}");
                return Error(audio==null?"请检查 Windows 中文语音包":"请检查本机语音模型和识别组件");
            }
#else
            return Error("当前平台暂不支持语音");
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        string recognizer;

        async Task<string> RecognizeMobile(string audio, System.Threading.CancellationToken token)
        {
            var profile=Profile;
            recognizer="FunASR · "+profile.Subject;
            info.text="正在用"+profile.Subject+"词表识别语音…";
            // Resume on the Unity thread before changing the UI or invoking the fallback.
            string result=await FetchTranscript(audio,profile.Library,token);
            token.ThrowIfCancellationRequested();
            if(result!=null)return result;
            recognizer="Vosk";
            info.text="服务器识别不可用，正在用 Vosk 离线识别…";
            return await Task.Run(()=>LocalVoice(null,audio),token);
        }

        void OnApplicationPause(bool paused)
        {
            if(paused && (capturing || decoding))CancelRecording();
        }
#endif

        void CancelRecording()
        {
            if(decoding)
            {
                CancelRequest();
                pending=null;
                decoding=false;
                info.text="已取消识别";
            }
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
#if UNITY_ANDROID && !UNITY_EDITOR
            if(decoding){CancelRecording();return;}
#endif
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
#if UNITY_ANDROID && !UNITY_EDITOR
                request=new System.Threading.CancellationTokenSource();
                pending=RecognizeMobile(audio,request.Token);
#else
                pending=Task.Run(()=>LocalVoice(null,audio));
                info.text="正在本地识别语音…";
#endif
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
#if UNITY_ANDROID && !UNITY_EDITOR
            record.text=capturing?"结束":decoding?"取消识别":"说话";
#else
            record.text=capturing?"结束":decoding?"识别中":"说话";
#endif
            autoButton.text=automatic?"自动发送":"先确认";
            readButton.text=(studio.Speaking || replaying)?"停止朗读":reading?"朗读开":"朗读关";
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
                if(string.IsNullOrEmpty(lastAudio))info.text=response?.error ?? "本地朗读失败，请检查系统语音包";
                else if(dialog.gameObject.activeSelf)PlayReply();
                return;
            }
            if(decoding)
            {
                decoding=false;
                composer.text=response?.transcript?.Trim() ?? "";
                info.text=!string.IsNullOrWhiteSpace(response?.error) ? response.error :
                    composer.text.Length>0 ? "请确认文字后发送" : "语音识别失败，请重试";
#if UNITY_ANDROID && !UNITY_EDITOR
                info.text=recognizer+" · "+info.text;
#endif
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
                lastAudio=null;
                if(dialog.gameObject.activeSelf && reading) Replay();
                if(!string.IsNullOrEmpty(response.error))info.text=response.error;
            }
            question=null;
            RepaintChat();
        }
    }
}
