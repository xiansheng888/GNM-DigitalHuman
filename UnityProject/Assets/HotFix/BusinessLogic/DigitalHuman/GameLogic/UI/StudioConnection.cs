using System;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;
using static DigitalHuman.StudioColors;

namespace DigitalHuman
{
    public sealed partial class StudioPanel
    {
        string defaultUrl, addressPref, trustedKey;
        RectTransform connectionPanel;
        InputField addressField;
        Text activeAddress, connectionHint;
        CancellationTokenSource checking;

        [Serializable] sealed class ConnectionStatus
        {
            public string service;
            public bool ready, asr_ready;
        }

        static bool TryAddress(string input, out string url)
        {
            url = null;
            var match = Regex.Match(input.Trim(), @"\A(?:https://)?([0-9]{1,3}(?:\.[0-9]{1,3}){3})(?::18643)?/?\z", RegexOptions.IgnoreCase);
            if (!match.Success) return false;
            string host = match.Groups[1].Value;
            var parts = host.Split('.');
            foreach (string part in parts)
                if ((part.Length > 1 && part[0] == '0') || !byte.TryParse(part, out _)) return false;
            int second = int.Parse(parts[1]);
            if (!(parts[0] == "10" || (parts[0] == "172" && second >= 16 && second <= 31)
                  || (parts[0] == "192" && second == 168))) return false;
            url = "https://" + host + ":18643";
            return true;
        }

        void BuildConnection()
        {
            connectionPanel = Box("Connection",0,0,1280,720);
            Fill(connectionPanel,new Color(0,0,0,.68f)).raycastTarget=true;
            var card=Box("Server",310,145,660,430,connectionPanel);
            Fill(card,Hex("0B1B2A")).raycastTarget=true;
            Fill(Box("Accent",0,0,660,4,card),Accent);
            Label("服务器连接设置",32,22,420,52,27,Color.white,card);
            Choice("关闭",524,22,104,CloseConnection,()=>false,card);
            activeAddress=Label("",32,80,596,42,19,Accent,card);
            Label("服务器地址   /   可直接输入局域网 IP",32,132,596,36,18,Muted,card);
            var field=Box("Address",32,176,596,56,card);
            var paper=Fill(field,Color.white);
            paper.raycastTarget=true;
            var draft=Label("",14,0,568,56,22,Dark,field);
            var placeholder=Label("例如  10.0.0.20",14,0,568,56,20,Hex("537082"),field);
            addressField=field.gameObject.AddComponent<InputField>();
            addressField.targetGraphic=paper;
            addressField.textComponent=draft;
            addressField.placeholder=placeholder;
            addressField.characterLimit=64;
            addressField.keyboardType=TouchScreenKeyboardType.URL;
            addressField.lineType=InputField.LineType.SingleLine;
            addressField.onValueChanged.AddListener(_=>{
                CancelCheck();
                connectionHint.text="保存前会验证服务器身份和访问权限。";
            });
            connectionHint=Label("",32,240,596,78,19,Muted,card);
            Choice("恢复默认",32,344,132,()=>{if(defaultUrl!=null)addressField.text=defaultUrl;},()=>false,card);
#if UNITY_ANDROID && !UNITY_EDITOR
            Choice("扫码配置",180,344,132,BeginScan,()=>false,card);
            BuildScanner();
#endif
            Choice("测试连接",328,344,140,()=>CheckConnection(false),()=>false,card);
            Choice("保存",484,344,144,()=>CheckConnection(true),()=>true,card);
            connectionPanel.gameObject.SetActive(false);
        }

        void OpenConnection()
        {
            connectionPanel.gameObject.SetActive(true);
            activeAddress.text="当前连接地址    "+ServiceUrl;
            addressField.text=ServiceUrl;
            addressField.interactable=defaultUrl!=null;
            connectionHint.text=defaultUrl==null ? "本安装包仅限本机使用，请安装已配对的局域网版本。" :
                "知识库、自由对话和语音识别共用此地址。保存后立即生效。";
        }

        void CancelCheck()
        {
            var previous=checking;
            checking=null;
            previous?.Cancel();
        }

        void CloseConnection()
        {
            CancelCheck();
#if UNITY_ANDROID && !UNITY_EDITOR
            StopScan(false);
#endif
            if(connectionPanel)connectionPanel.gameObject.SetActive(false);
        }

        async void CheckConnection(bool save)
        {
            if(defaultUrl==null || checking!=null)return;
            if(!TryAddress(addressField.text,out string target))
            {
                connectionHint.text="请输入局域网 IPv4 地址，端口固定为 18643，仅支持 HTTPS。";
                return;
            }
            if(pending!=null || acquiring || capturing || decoding)
            {
                connectionHint.text="请先结束录音或等待当前请求完成。";
                return;
            }
            connectionHint.text="正在验证服务器身份和访问权限…";
            using(var timeout=new CancellationTokenSource(5000))
            {
                checking=timeout;
                try
                {
                    using(var body=new StringContent("{}",Encoding.UTF8,"application/json"))
                    using(var response=await knowledge.PostAsync(target+"/api/connection",body,timeout.Token))
                    {
                        var data=await response.Content.ReadAsStringAsync();
                        if(!this || checking!=timeout)return;
                        if(!response.IsSuccessStatusCode)
                        {
                            connectionHint.text="验证失败，请检查客户端授权、所在网段和服务器版本。";
                            return;
                        }
                        var status=JsonUtility.FromJson<ConnectionStatus>(data);
                        if(status==null || status.service!="prism-knowledge" || !status.ready)
                        {
                            connectionHint.text="知识库尚未就绪，请稍后重试。";
                            return;
                        }
                        if(save)
                        {
                            if(target==defaultUrl)PlayerPrefs.DeleteKey(addressPref);
                            else PlayerPrefs.SetString(addressPref,target);
                            PlayerPrefs.Save();
                            ServiceUrl=target;
                            activeAddress.text="当前连接地址    "+target;
                        }
                        connectionHint.text=(save?"已保存并生效":"测试通过，点击保存后生效")+
                            (status.asr_ready?"  ·  语音识别就绪":"  ·  服务端语音识别暂不可用");
                    }
                }
                catch(Exception)
                {
                    if(this && checking==timeout)
                        connectionHint.text=timeout.IsCancellationRequested?"连接超时，请检查局域网与服务器地址。":"连接失败，请检查网络、地址及服务器证书是否与本应用配对。";
                }
                finally {if(checking==timeout)checking=null;}
            }
        }

        void UpdateConnection()
        {
            if(!connectionPanel || !connectionPanel.gameObject.activeSelf)return;
#if UNITY_ANDROID && !UNITY_EDITOR
            if(scanPanel.gameObject.activeSelf)
            {
                if(Input.GetKeyDown(KeyCode.Escape))StopScan(true);
                else ReadCode();
                return;
            }
#endif
            if(Input.GetKeyDown(KeyCode.Escape))CloseConnection();
        }
    }
}
