#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Android;
using UnityEngine.UI;
using ZXing;
using static DigitalHuman.StudioColors;

namespace DigitalHuman
{
    public sealed partial class StudioPanel
    {
        RectTransform scanPanel;
        RawImage scanView;
        WebCamTexture scanner;
        string resumeDevice;
        Color32[] pixels;
        byte[] luminance;
        float scanDeadline, nextDecode;
        Task<string> scanTask;
        const string CodePrefix="prism-lan:1:";

        void BuildScanner()
        {
            scanPanel=Box("Scanner",0,0,1280,720,connectionPanel);
            Fill(scanPanel,Hex("0B1B2A")).raycastTarget=true;
            Label("对准知识库管理页的「手机扫码」二维码",120,14,1040,60,25,Accent,scanPanel,true);
            var rect=Box("Camera",640,341,1,1,scanPanel);
            rect.pivot=new Vector2(.5f,.5f);
            scanView=rect.gameObject.AddComponent<RawImage>();
            scanView.raycastTarget=false;
            Choice("取消扫码",540,626,200,()=>StopScan(true),()=>false,scanPanel);
            scanPanel.gameObject.SetActive(false);
        }

        void BeginScan()
        {
            if(defaultUrl==null || studio.Requesting)return;
            CancelCheck();
            if(!Permission.HasUserAuthorizedPermission(Permission.Camera))
            {
                var callbacks=new PermissionCallbacks();
                callbacks.PermissionGranted+=_=>{if(this && connectionPanel.gameObject.activeSelf)StartScan();};
                callbacks.PermissionDenied+=_=>{if(this)connectionHint.text="未授权摄像头，可手动输入服务器地址。";};
                callbacks.PermissionDeniedAndDontAskAgain+=_=>{if(this)connectionHint.text="请在系统设置中允许相机权限，或手动输入地址。";};
                Permission.RequestUserPermission(Permission.Camera,callbacks);
                return;
            }
            StartScan();
        }

        void StartScan()
        {
            if(scanner)return;
            try
            {
                var cameras=WebCamTexture.devices;
                if(cameras.Length==0)throw new InvalidOperationException();
                var rear=Array.FindIndex(cameras,c=>!c.isFrontFacing);
                if(studio.Tracking)
                {
                    resumeDevice=studio.VideoDevice;
                    studio.ToggleCamera();
                }
                scanner=new WebCamTexture(cameras[Math.Max(0,rear)].name,960,720,24);
                scanView.texture=scanner;
                scanner.Play();
                scanDeadline=Time.unscaledTime+45;
                nextDecode=0;
                scanPanel.gameObject.SetActive(true);
                connectionHint.text="扫码已取消，可手动输入地址。";
            }
            catch(Exception)
            {
                StopScan(true);
                connectionHint.text="无法打开摄像头，请检查权限或手动输入地址。";
            }
        }

        void StopScan(bool resume)
        {
            if(scanPanel)scanPanel.gameObject.SetActive(false);
            if(scanView)scanView.texture=null;
            if(scanner){scanner.Stop();Destroy(scanner);scanner=null;}
            scanTask=null;
            pixels=null;
            luminance=null;
            if(resume && studio)studio.ResumeTracking(resumeDevice);
            resumeDevice=null;
        }

        void ReadCode()
        {
            if(Time.unscaledTime>scanDeadline)
            {
                StopScan(true);
                connectionHint.text="扫码超时，请重试或手动输入地址。";
                return;
            }
            if(scanTask!=null)
            {
                if(!scanTask.IsCompleted)return;
                var code=scanTask.Status==TaskStatus.RanToCompletion?scanTask.Result:null;
                scanTask=null;
                if(code!=null)
                {
                    StopScan(true);
                    if(!code.StartsWith(CodePrefix,StringComparison.Ordinal) ||
                       !TryAddress(code.Substring(CodePrefix.Length),out string target))
                    {
                        connectionHint.text="二维码无效，请扫描知识库管理页提供的二维码。";
                        return;
                    }
                    addressField.text=target;
                    CheckConnection(false);
                    return;
                }
            }
            if(!scanner || !scanner.didUpdateThisFrame || scanner.width<=16 || Time.unscaledTime<nextDecode)return;
            nextDecode=Time.unscaledTime+.25f;
            int w=scanner.width,h=scanner.height,rotation=scanner.videoRotationAngle;
            float scale=520f/Mathf.Max(w,h);
            scanView.rectTransform.sizeDelta=new Vector2(w*scale,h*scale);
            scanView.rectTransform.localRotation=Quaternion.Euler(0,0,-rotation);
            bool flip=scanner.videoVerticallyMirrored;
            scanView.uvRect=flip?new Rect(0,1,1,-1):new Rect(0,0,1,1);
            if(pixels==null || pixels.Length!=w*h){pixels=new Color32[w*h];luminance=new byte[w*h];}
            scanner.GetPixels32(pixels);
            var frame=pixels;
            var gray=luminance;
            scanTask=Task.Run(()=>{
                for(int y=0;y<h;y++)
                {
                    int row=(flip?y:h-1-y)*w;
                    for(int x=0;x<w;x++)
                    {
                        var c=frame[row+x];
                        gray[y*w+x]=(byte)((c.r+2*c.g+c.b)>>2);
                    }
                }
                var reader=new BarcodeReaderGeneric();
                reader.Options.PossibleFormats=new List<BarcodeFormat>{BarcodeFormat.QR_CODE};
                return reader.Decode(gray,w,h,RGBLuminanceSource.BitmapFormat.Gray8)?.Text;
            });
        }
    }
}
#endif
