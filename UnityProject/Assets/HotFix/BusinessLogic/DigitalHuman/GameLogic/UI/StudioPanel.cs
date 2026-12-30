using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System;
using System.Collections.Generic;
using static DigitalHuman.StudioColors;

namespace DigitalHuman {
    public sealed partial class StudioPanel : MonoBehaviour {
        readonly List<Action> refresh=new List<Action>();
        Font font;
        RectTransform panel;
        Canvas canvas;
        PortraitStudio studio;
        Text state, videoStatus, micStatus, mouthStatus, gain;
        RectTransform devices;
        float refreshAt;
        RectTransform level;
        Type imageType,buttonType;
        static readonly Color Muted=Hex("ABC2D1"),Accent=Hex("79F2D4"),Dark=Hex("102536");
        RectTransform Box(string name,float x,float y,float w,float h,Transform parent=null) {
            var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent?parent:panel,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);
            rect.anchoredPosition=new Vector2(x,-y);rect.sizeDelta=new Vector2(w,h);
            return rect;
        }
        Image Fill(RectTransform r,Color c) {
            var img=(Image)r.gameObject.AddComponent(imageType);
            img.color=c; img.raycastTarget=false;return img;
        }
        Text Label(string s,float x,float y,float w,float h,int size,Color color,Transform parent=null,bool center=false){
            var txt=Box(s,x,y,w,h,parent).gameObject.AddComponent<StudioText>();
            txt.supportRichText=false;txt.font=font;txt.fontSize=size;txt.text=s;txt.color=color;txt.raycastTarget=false;
            txt.alignment=center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
            return txt;
        }
        Text Choice(string text,float x,float y,float w,Action onClick,Func<bool> selected,Transform group=null) {
            var r=Box(text,x,y,w,54,group);
            var bg=Fill(r,Dark);bg.raycastTarget=true;
            var b=(Button)r.gameObject.AddComponent(buttonType);b.targetGraphic=bg;
            b.onClick.AddListener(()=>onClick());
            var txt=Label(text,0,0,w,54,20,Color.white,r,true);
            refresh.Add(()=>{bool on=selected(); bg.color=on?Accent:Dark;txt.color=on?Dark:Color.white;});
            return txt;
        }
        RectTransform preview;
        RawImage feed;
        Vector2 previewStateSize, previewStatePosition;
        (int width,int height,int rotation,bool flip,bool left,bool settings) feedLayout;

        void BuildPreview()
        {
            previewStateSize=state.rectTransform.sizeDelta;
            previewStatePosition=state.rectTransform.anchoredPosition;
            preview=Box("Camera preview",0,0,0,0);
            Fill(preview,Accent);
            var picture=Box("Live feed",0,0,0,0,preview);
            picture.anchorMin=picture.anchorMax=picture.pivot=new Vector2(.5f,.5f);
            feed=picture.gameObject.AddComponent<RawImage>();
            feed.raycastTarget=false;
            preview.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if(!preview)return;
            var source=studio.PreviewFeed;
            if(!source || source.width<=32 || source.height<=32)
            {
                if(preview.gameObject.activeSelf)
                {
                    preview.gameObject.SetActive(false);
                    feed.texture=null;
                    state.rectTransform.sizeDelta=previewStateSize;
                    state.rectTransform.anchoredPosition=previewStatePosition;
                }
                return;
            }

            // Share the camera texture. Correct the sensor flip before rotating, as in FaceInput.
            int angle=source.videoRotationAngle;
            bool sideways=angle%180!=0;
            bool left=dialog.gameObject.activeSelf;
            var layout=(source.width,source.height,angle,source.videoVerticallyMirrored,left,devices.gameObject.activeSelf);
            if(preview.gameObject.activeSelf && feed.texture==source && feedLayout==layout)return;
            feedLayout=layout;
            float limit=left ? (devices.gameObject.activeSelf ? 108 : 222) : 242;
            float scale=limit/Mathf.Max(source.width,source.height);
            var size=new Vector2(source.width*scale,source.height*scale);
            var upright=sideways ? new Vector2(size.y,size.x) : size;
            var picture=feed.rectTransform;
            feed.texture=source;
            feed.uvRect=source.videoVerticallyMirrored ? new Rect(0,1,1,-1) : new Rect(0,0,1,1);
            picture.localRotation=Quaternion.Euler(0,0,-angle);
            picture.sizeDelta=size;
            preview.sizeDelta=upright+Vector2.one*4;
            // Keep the preview clear of the face, scene selector and expanded chat.
            preview.anchoredPosition=new Vector2(left ? 474-preview.sizeDelta.x : 1036-preview.sizeDelta.x,
                left ? -132 : -22);
            state.rectTransform.sizeDelta=new Vector2(186,100);
            state.rectTransform.anchoredPosition=new Vector2(1046,-10);
            if(!preview.gameObject.activeSelf)preview.gameObject.SetActive(true);
#if UNITY_ANDROID && !UNITY_EDITOR
            Debug.Log($"Prism preview: {source.width}x{source.height}, rotation={angle}, flip={source.videoVerticallyMirrored}, display={upright.x:F0}x{upright.y:F0}, left={left}");
#endif
        }

        void DevicePanel(){
            devices=Box("Devices",36,132,316,373);
            Fill(devices,Hex("0B1B2A")).raycastTarget=true;
            videoStatus=Label("",16,7,284,80,17,Muted,devices);
            Choice("切换镜头",16,92,284,()=>studio.NextDevice(true),()=>false,devices);
            micStatus=Label("",16,150,284,82,17,Muted,devices);
            Choice("切换话筒",16,236,134,()=>studio.NextDevice(false),()=>false,devices);
            gain=Choice("灵敏度",160,236,140,studio.CycleGain,()=>false,devices);
            mouthStatus=Label("",16,300,284,60,18,Accent,devices);
            devices.gameObject.SetActive(false);
            Choice("输入设置",48,515,180,()=>{
                devices.gameObject.SetActive(!devices.gameObject.activeSelf);
                refreshAt=0;
            },()=>devices.gameObject.activeSelf);
        }
        static string ShortName(string name){
            if(string.IsNullOrEmpty(name))return "系统默认";
            return name.Length<=26?name:name.Substring(0,23)+"...";
        }
        void UpdateDevices(){
            if(!devices.gameObject.activeSelf || Time.unscaledTime<refreshAt)return;
            refreshAt=Time.unscaledTime+.15f;
            videoStatus.text=studio.Tracking?
                $"{ShortName(studio.VideoDevice)}\n{studio.Resolution}\n面捕 {studio.FaceFps:F0} FPS   /   {(studio.SeeingFace?"已识别":"寻找人脸")}":"摄像头已关闭";
            micStatus.text=studio.Listening?
                $"{ShortName(studio.MicDevice)}\n电平  {studio.MicDecibels:F1} dBFS\n{(studio.Monitoring?"正在监听":"监听已关闭")}":"麦克风已关闭";
            gain.text="灵敏度 "+studio.Sensitivity;
            mouthStatus.text=$"张嘴幅度  {studio.Jaw:F0}%"+(studio.SeeingFace?$"   /   闭眼  {studio.EyeClosure:F0}%":"");
        }
        public void Build(PortraitStudio s) {
            studio=s;
            ConfigureKnowledge(s);
            imageType=Type.GetType("CustomImage, Assembly-CSharp",true);
            buttonType=Type.GetType("CustomButton, Assembly-CSharp",true);
            font=s.uiFont?s.uiFont:Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","Microsoft YaHei UI","Noto Sans CJK SC","Noto Sans CJK","Droid Sans Fallback","Arial"},26);
            if(!font)font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var root=new GameObject("Director",typeof(Canvas),typeof(GraphicRaycaster));
            root.transform.SetParent(transform,false);
            canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            panel=new GameObject("Controls",typeof(RectTransform)).GetComponent<RectTransform>();
            panel.SetParent(root.transform,false);panel.sizeDelta=new Vector2(1280,720);
            if(!EventSystem.current)new GameObject("EventSystem",typeof(EventSystem),typeof(StandaloneInputModule)).transform.SetParent(transform,false);
            Fill(Box("mark",48,43,6,35),Accent);
            Label("数字人工作室",70,34,405,50,26,Color.white);
            Label("G N M     •     P O R T R A I T     S T U D I O",48,85,400,26,13,Muted);
            state=Label("",900,33,332,42,18,Accent);
            state.alignment=TextAnchor.MiddleRight;
            Label("01    形象与专长",48,185,180,35,18,Muted);
            Label("02    场景",1052,185,180,35,18,Muted);
            for(int i=0;i<3;i++){
                int id=i;
                Choice(PortraitLibrary.Names[i]+" · "+PortraitLibrary.Experts[i].Subject,48,235+64*i,180,()=>{
                    if(s.avatar==id)return;
                    s.SelectAvatar(id);
                    ResetExpert();
                },()=>s.avatar==id).fontSize=19;
                Choice(PortraitLibrary.Stages[i].Name,1052,235+64*i,180,()=>s.SelectStage(id),()=>s.stage==id);
            }
            if(s.Look){
                var style=Choice("",48,445,180,s.Look.ToggleStyle,()=>false);
                var frame=Choice("",48,598,180,s.Look.ToggleFrame,()=>false);
                refresh.Add(()=>{
                    style.text=s.Look.Natural?"经典外观":"自然外观";
                    frame.text=s.Look.WaistUp?"切换近景":"切换半身";
                });
            }
            var connectionButton=Choice("服务器设置",48,119,180,OpenConnection,()=>false).transform.parent.gameObject;
            DevicePanel();
            refresh.Add(()=>connectionButton.SetActive(!devices.gameObject.activeSelf));
            Choice("睁眼校准",1052,515,180,s.CalibrateEyes,()=>s.Calibrating);
            Choice("切换光强",1052,445,180,s.AdjustLight,()=>false);
            Choice("摄像头",288,598,164,s.ToggleCamera,()=>s.Tracking);
            Choice("麦克风",468,598,164,s.ToggleMic,()=>s.ManualMic && !acquiring);
            Choice("原声监听",648,598,164,s.ToggleMonitor,()=>s.Monitoring);
            Choice("表情演示",828,598,164,s.ToggleDemo,()=>s.Demo);
            BuildDialogue();
            BuildPreview();
            level=Box("RMS",468,648,0,4);
            Fill(level,Hex("318278"));
            Label("对话录音发往知识库服务器识别，失败时转为本机识别",340,662,600,30,16,Muted,null,true);
            BuildConnection();
        }
        void Update(){
            var safe=Screen.safeArea;
            canvas.scaleFactor=Mathf.Max(.1f,Mathf.Min(safe.width/1280,safe.height/720));
            panel.anchoredPosition=(safe.center-new Vector2(Screen.width,Screen.height)*.5f)/canvas.scaleFactor;
            UpdateDialogue();
            UpdateConnection();
            foreach(var repaint in refresh) repaint();
            state.text=studio.State;
            UpdateDevices();
            level.sizeDelta=new Vector2(studio.ManualMic && !acquiring ? studio.Level*164 : 0,4);
        }
    }
}
