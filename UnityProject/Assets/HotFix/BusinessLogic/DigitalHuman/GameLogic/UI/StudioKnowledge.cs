using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalHuman
{
    public sealed partial class StudioPanel
    {
        [Serializable]
        sealed class AskRequest
        {
            public string @base, question, previous;
        }

        [Serializable]
        sealed class Passage
        {
            public string path, location, quote, body;
            public bool example;
        }

        [Serializable]
        sealed class Answer
        {
            public string @base, status, answer;
            public Passage[] sources;
        }

        [Serializable] sealed class ConnectionProfile
        {
            public string url, certificate, access;
        }
        HttpClient knowledge;
        string ServiceUrl;

        void ConfigureKnowledge(PortraitStudio owner)
        {
#if UNITY_EDITOR
            string json = PortraitStudio.LocalProfile();
#else
            string json = owner.knowledgeProfile;
#endif
            var handler = new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false, UseCookies = false };
            ServiceUrl = "http://127.0.0.1:18643";
            if (!string.IsNullOrWhiteSpace(json))
            {
                var profile = JsonUtility.FromJson<ConnectionProfile>(json);
                var uri = new Uri(profile.url);
                if (uri.Scheme != Uri.UriSchemeHttps || uri.HostNameType != UriHostNameType.IPv4 ||
                    uri.Port != 18643 || string.IsNullOrEmpty(profile.certificate) || string.IsNullOrEmpty(profile.access))
                    throw new InvalidOperationException("Invalid LAN connection profile");
                ServiceUrl = uri.GetLeftPart(UriPartial.Authority);
                defaultUrl = ServiceUrl;
                using (var original = new System.Security.Cryptography.X509Certificates.X509Certificate2(Convert.FromBase64String(profile.certificate)))
                {
                    trustedKey = original.GetPublicKeyString();
                    addressPref = "Prism.Server." + trustedKey.Substring(trustedKey.Length - 48);
                }
                if (TryAddress(PlayerPrefs.GetString(addressPref, ""), out var saved)) ServiceUrl = saved;
                // IP changes reissue the certificate under the same deployment RSA key.
                handler.ServerCertificateCustomValidationCallback = (message, cert, chain, errors) =>
                    cert != null && DateTime.Now >= cert.NotBefore && DateTime.Now <= cert.NotAfter &&
                    cert.GetKeyAlgorithm() == "1.2.840.113549.1.1.1" && cert.GetPublicKeyString() == trustedKey;
                knowledge = new HttpClient(handler);
                knowledge.DefaultRequestHeaders.Add("X-Prism-Access", profile.access);
            }
            else knowledge = new HttpClient(handler);
            knowledge.Timeout = TimeSpan.FromSeconds(55);
        }

        [Serializable] sealed class ChatAnswer { public string reply, error; }
        bool expert = true, follow;
        string previousQuestion;
        readonly List<string> references = new List<string>();
        CancellationTokenSource request;
        Text modeButton, followButton, privacy;
        PortraitLibrary.Expert Profile => PortraitLibrary.Experts[identity];

        void ResetExpert()
        {
            expert = true;
            ClearDialogue();
        }

        void BuildExpertControls()
        {
            modeButton = Choice("", 16, 490, 185, () =>
            {
                expert = !expert;
                ClearDialogue();
            }, () => false, dialog);
            followButton = Choice("", 209, 490, 185, () =>
            {
                if (pending != null) return;
                if (string.IsNullOrEmpty(previousQuestion)) { info.text = "有了带出处的回答后，才可追问"; return; }
                follow = !follow;
                info.text = follow ? "下次提问会附上同一角色的上一问" : "下次只发当前问题";
            }, () => follow, dialog);
            privacy = Label("最近 6 轮文字发给 DeepSeek", 209, 490, 185, 54, 15, Muted, dialog, true);
            var suggest = Choice("填入例题", 292, 311, 102, () =>
            {
                if (pending == null && !capturing && !acquiring && composer.text.Length == 0)
                    composer.text = Profile.Example;
            }, () => false, dialog);
            suggest.fontSize = 17;
            refresh.Add(() =>
            {
                followButton.text = follow ? "追问开" : "追问关";
                bool available = expert && conversation.Count == 0 && pending == null && !capturing && !acquiring && composer.text.Length == 0;
                if (suggest.transform.parent.gameObject.activeSelf != available)
                {
                    suggest.transform.parent.gameObject.SetActive(available);
                    info.rectTransform.sizeDelta = new Vector2(available ? 268 : 380, 49);
                }
            });
            info.rectTransform.sizeDelta = new Vector2(268, 49);
        }

        void CancelRequest()
        {
            request?.Cancel();
            request?.Dispose();
            request = null;
        }

        void ResetKnowledge()
        {
            CancelRequest();
            follow = false;
            previousQuestion = null;
            references.Clear();
            heading.text = PortraitLibrary.Names[identity] + " · " + (expert ? Profile.Title : "自由聊");
            modeButton.text = expert ? "切自由聊" : "切知识库";
            followButton.transform.parent.gameObject.SetActive(expert);
            privacy.gameObject.SetActive(!expert);
            composer.characterLimit = expert ? 360 : 500;
        }

        string Greeting()
        {
            string name = PortraitLibrary.Names[identity];
            if (!expert) return "你好，我是" + name + "。现在是自由聊，不查知识库。";
            return "你好，我是" + Profile.Title + name + "。";
        }

        string Welcome()
        {
            if (!expert) return Greeting() + "\n\n可以和我聊天，也可以让我帮你拟一份演讲稿。";
            return Greeting() + "\n\n当前资料仅供试用。" +
                "\n试试问我「" + Profile.Example + "」";
        }

        void AskKnowledge(string text)
        {
            string library = Profile.Library;
            string json = JsonUtility.ToJson(new AskRequest
            {
                @base = library,
                question = text,
                previous = follow ? previousQuestion ?? "" : ""
            });
            request = new CancellationTokenSource();
            pending = FetchAnswer(json, library, request.Token);
        }

        [Serializable] sealed class TranscribeRequest { public string audio, @base; }

        // null means the service is unavailable. A valid empty transcript is silence.
        async Task<string> FetchTranscript(string audio, string library, CancellationToken token)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(6));
            try
            {
                string json = JsonUtility.ToJson(new TranscribeRequest { audio = audio, @base = library });
                using var body = new StringContent(json, Encoding.UTF8, "application/json");
                using var response = await knowledge.PostAsync(ServiceUrl + "/api/transcribe", body, timeout.Token).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode) return null;
                string raw = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                var result = JsonUtility.FromJson<Result>(raw);
                if (result == null || result.@base != library) return null;
                if (!string.IsNullOrWhiteSpace(result.transcript)) return raw;
                if (result.transcript == "" && !string.IsNullOrWhiteSpace(result.error))
                    return Error("未检测到清晰语音，请重新说话");
                return null;
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested) { return null; }
            catch (HttpRequestException) { return null; }
            catch (System.Net.Sockets.SocketException) { return null; }
            catch (System.Net.WebException) { return null; }
            catch (System.IO.IOException) { return null; }
            catch (ArgumentException) { return null; }
        }

        async Task<string> FetchAnswer(string json, string library, CancellationToken token)
        {
            bool free = library == null;
            string service = free ? "自由聊" : "知识库";
            try
            {
                using var body = new StringContent(json, Encoding.UTF8, "application/json");
                using var response = await knowledge.PostAsync(ServiceUrl + (free ? "/api/chat" : "/api/ask"), body, token).ConfigureAwait(false);
                if ((int)response.StatusCode == 403)
                    return Error("访问受限，请检查局域网和客户端版本");
                if (!response.IsSuccessStatusCode)
                    return Error(free && (int)response.StatusCode == 404
                        ? "服务器版本过旧，请重启新版知识库服务"
                        : service + "请求失败（" + (int)response.StatusCode + "），请稍后重试");
                string raw = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                if (free)
                {
                    var chat = JsonUtility.FromJson<ChatAnswer>(raw);
                    if (string.IsNullOrWhiteSpace(chat?.reply))
                        return Error(chat?.error ?? "自由聊未返回正文，请重试");
                    return JsonUtility.ToJson(new Result { reply = chat.reply });
                }
                var a = JsonUtility.FromJson<Answer>(raw);
                if (a == null || a.@base != library || string.IsNullOrWhiteSpace(a.answer))
                    return Error("知识库返回异常，请检查服务器");
                bool verified = a.status == "answered";
                bool local = a.status == "local_only" || a.status == "unverified";
                if (!verified && !local && a.status != "insufficient") return Error("无法识别知识库回复");
                var lines = new List<string>();
                if ((verified || local) && a.sources != null)
                {
                    foreach (var source in a.sources)
                    {
                        if (source == null || string.IsNullOrEmpty(source.path) || source.example)
                            return Error("资料来源异常，请重新提问");
                        if (verified && string.IsNullOrWhiteSpace(source.quote)) continue;
                        string label = System.IO.Path.GetFileName(source.path) + " · " + source.location;
                        if (!lines.Contains(label)) lines.Add(label);
                        if (local && !string.IsNullOrEmpty(source.body))
                        {
                            lines.Add(source.body.Length > 180 ? source.body.Substring(0, 180) + "…" : source.body);
                            break;
                        }
                    }
                }
                if (verified && lines.Count == 0) return Error("回答缺少出处，请重新提问");
                string citation = lines.Count == 0 ? "" : "\n" + (verified ? "出处  " : "检索片段  ") + string.Join("\n", lines);
                return JsonUtility.ToJson(new Result { reply = a.answer, citation = citation, verified = verified });
            }
            catch (OperationCanceledException) { return Error("服务器请求超时，请稍后重试"); }
            catch (HttpRequestException)
            {
                return Error("服务未连接，请检查网络和服务器 " + ServiceUrl);
            }
            catch (Exception) { return Error("服务器响应异常，请检查服务版本"); }
        }

        static string Error(string message) => JsonUtility.ToJson(new Result { error = message });
    }
}
