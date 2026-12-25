using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace HakimiPet
{
    public class ChatTurn
    {
        public string Role;
        public string Content;
    }

    /// <summary>
    /// 零依赖纯原生 AI 闲聊客户端：
    /// 兼容 OpenAI 格式（DeepSeek / OpenAI / SiliconFlow / OpenRouter / 本地 Ollama）与 Google Gemini REST API。
    /// 未配置 API Key 时自动切换为可爱的离线猫娘回复，绝不强制联网。
    /// </summary>
    public class LlmChatClient
    {
        private readonly List<ChatTurn> _history = new List<ChatTurn>();
        private readonly Random _rng = new Random();

        public void ClearHistory()
        {
            lock (_history) { _history.Clear(); }
        }

        public void SendAsync(PetSettings settings, int affectionLevel, string userText, Action<string, bool> onDone)
        {
            string input = (userText ?? "").Trim();
            if (string.IsNullOrEmpty(input)) return;

            string baseUrl = (settings.LlmBaseUrl ?? "").Trim().TrimEnd('/');
            string model = (settings.LlmModel ?? "").Trim();
            string apiKey = (settings.LlmApiKey ?? "").Trim();
            bool isLocalOllama = baseUrl.IndexOf("localhost", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 baseUrl.IndexOf("127.0.0.1", StringComparison.OrdinalIgnoreCase) >= 0;

            if (string.IsNullOrEmpty(apiKey) && !isLocalOllama)
            {
                // Offline cute catgirl response
                ThreadPool.QueueUserWorkItem(delegate
                {
                    Thread.Sleep(320);
                    string reply = BuildOfflineReply(affectionLevel, input);
                    if (onDone != null) onDone(reply, false);
                });
                return;
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls;
                    string sysPrompt = BuildPersonaPrompt(affectionLevel);
                    string reply;
                    if (baseUrl.IndexOf("generativelanguage.googleapis.com", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        reply = CallGeminiApi(baseUrl, model, apiKey, sysPrompt, input);
                    }
                    else
                    {
                        reply = CallOpenAiCompatibleApi(baseUrl, model, apiKey, sysPrompt, input);
                    }

                    lock (_history)
                    {
                        _history.Add(new ChatTurn { Role = "user", Content = input });
                        _history.Add(new ChatTurn { Role = "assistant", Content = reply });
                        while (_history.Count > 12) _history.RemoveAt(0);
                    }
                    if (onDone != null) onDone(reply, true);
                }
                catch (WebException wex)
                {
                    string errDetail = wex.Message;
                    try
                    {
                        if (wex.Response != null)
                        {
                            using (StreamReader sr = new StreamReader(wex.Response.GetResponseStream(), Encoding.UTF8))
                            {
                                string body = sr.ReadToEnd();
                                if (body.Length > 120) body = body.Substring(0, 120) + "…";
                                errDetail = body;
                            }
                        }
                    }
                    catch { }
                    if (onDone != null) onDone("呜…连不上 AI 接口了喵（点右上角 ⚙ 检查 BaseURL / Key）：" + errDetail, false);
                }
                catch (Exception ex)
                {
                    if (onDone != null) onDone("呜…小脑袋卡壳了一下喵：" + ex.Message, false);
                }
            });
        }

        private string BuildPersonaPrompt(int lv)
        {
            string tone = (lv <= 1)
                ? "你目前对主人还有一点点傲娇和戒备，嘴硬心软。"
                : (lv == 2
                    ? "你是主人熟悉又默契的编程搭档，元气可爱、乐于助人。"
                    : (lv == 3
                        ? "你非常亲近粘着主人，说话软萌贴心、经常撒娇鼓励主人。"
                        : "你与主人达到了灵魂共鸣，极度温柔宠溺又俏皮，是最忠实的小猫娘伙伴。"));
            return "你是住在 Windows 桌面上的二次元猫娘桌宠「哈基米」（淡紫蓝双丸子长发、左玫红右金黄异色瞳、右耳戴四角星发卡）。" +
                   tone +
                   "请用简洁、生动、带一点「喵~」语气的简体中文回复，每次控制在 1~3 句（80字以内），不要输出长篇 Markdown。";
        }

        private string CallOpenAiCompatibleApi(string baseUrl, string model, string apiKey, string sysPrompt, string userText)
        {
            if (string.IsNullOrEmpty(baseUrl)) baseUrl = "https://api.deepseek.com/v1";
            if (string.IsNullOrEmpty(model)) model = "deepseek-chat";
            string url = baseUrl.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)
                ? baseUrl
                : (baseUrl + "/chat/completions");

            List<Dictionary<string, object>> msgs = new List<Dictionary<string, object>>();
            msgs.Add(MakeMsg("system", sysPrompt));
            lock (_history)
            {
                for (int i = 0; i < _history.Count; i++)
                {
                    msgs.Add(MakeMsg(_history[i].Role, _history[i].Content));
                }
            }
            msgs.Add(MakeMsg("user", userText));

            Dictionary<string, object> payloadObj = new Dictionary<string, object>();
            payloadObj["model"] = model;
            payloadObj["messages"] = msgs;
            payloadObj["max_tokens"] = 220;
            payloadObj["temperature"] = 0.8;

            JavaScriptSerializer ser = new JavaScriptSerializer();
            byte[] data = Encoding.UTF8.GetBytes(ser.Serialize(payloadObj));

            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "POST";
            req.ContentType = "application/json; charset=utf-8";
            if (!string.IsNullOrEmpty(apiKey)) req.Headers.Add("Authorization", "Bearer " + apiKey);
            req.Timeout = 20000;
            req.ReadWriteTimeout = 20000;
            req.ContentLength = data.Length;
            using (Stream s = req.GetRequestStream()) s.Write(data, 0, data.Length);

            string json;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                json = sr.ReadToEnd();
            }

            Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
            if (root != null && root.ContainsKey("choices"))
            {
                object[] choices = root["choices"] as object[];
                if (choices != null && choices.Length > 0)
                {
                    Dictionary<string, object> c0 = choices[0] as Dictionary<string, object>;
                    if (c0 != null && c0.ContainsKey("message"))
                    {
                        Dictionary<string, object> msg = c0["message"] as Dictionary<string, object>;
                        if (msg != null && msg.ContainsKey("content") && msg["content"] != null)
                        {
                            return msg["content"].ToString().Trim();
                        }
                    }
                }
            }
            return "喵？接口返回了空内容呢…";
        }

        private string CallGeminiApi(string baseUrl, string model, string apiKey, string sysPrompt, string userText)
        {
            if (string.IsNullOrEmpty(model)) model = "gemini-2.5-flash";
            string url = string.Format("{0}/v1beta/models/{1}:generateContent?key={2}",
                baseUrl, Uri.EscapeDataString(model), Uri.EscapeDataString(apiKey));

            List<Dictionary<string, object>> contents = new List<Dictionary<string, object>>();
            lock (_history)
            {
                for (int i = 0; i < _history.Count; i++)
                {
                    string gRole = (_history[i].Role == "assistant") ? "model" : "user";
                    contents.Add(MakeGeminiTurn(gRole, _history[i].Content));
                }
            }
            contents.Add(MakeGeminiTurn("user", userText));

            Dictionary<string, object> sysPart = new Dictionary<string, object>();
            sysPart["text"] = sysPrompt;
            Dictionary<string, object> sysInst = new Dictionary<string, object>();
            sysInst["parts"] = new object[] { sysPart };

            Dictionary<string, object> payloadObj = new Dictionary<string, object>();
            payloadObj["system_instruction"] = sysInst;
            payloadObj["contents"] = contents;

            JavaScriptSerializer ser = new JavaScriptSerializer();
            byte[] data = Encoding.UTF8.GetBytes(ser.Serialize(payloadObj));

            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "POST";
            req.ContentType = "application/json; charset=utf-8";
            req.Timeout = 20000;
            req.ReadWriteTimeout = 20000;
            req.ContentLength = data.Length;
            using (Stream s = req.GetRequestStream()) s.Write(data, 0, data.Length);

            string json;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                json = sr.ReadToEnd();
            }

            Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
            if (root != null && root.ContainsKey("candidates"))
            {
                object[] cands = root["candidates"] as object[];
                if (cands != null && cands.Length > 0)
                {
                    Dictionary<string, object> c0 = cands[0] as Dictionary<string, object>;
                    if (c0 != null && c0.ContainsKey("content"))
                    {
                        Dictionary<string, object> content = c0["content"] as Dictionary<string, object>;
                        if (content != null && content.ContainsKey("parts"))
                        {
                            object[] parts = content["parts"] as object[];
                            if (parts != null && parts.Length > 0)
                            {
                                Dictionary<string, object> p0 = parts[0] as Dictionary<string, object>;
                                if (p0 != null && p0.ContainsKey("text") && p0["text"] != null)
                                {
                                    return p0["text"].ToString().Trim();
                                }
                            }
                        }
                    }
                }
            }
            return "喵？Gemini 没返回文本呢…";
        }

        private static Dictionary<string, object> MakeMsg(string role, string content)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["role"] = role;
            d["content"] = content;
            return d;
        }

        private static Dictionary<string, object> MakeGeminiTurn(string role, string text)
        {
            Dictionary<string, object> part = new Dictionary<string, object>();
            part["text"] = text;
            Dictionary<string, object> turn = new Dictionary<string, object>();
            turn["role"] = role;
            turn["parts"] = new object[] { part };
            return turn;
        }

        private string BuildOfflineReply(int lv, string input)
        {
            string s = input.ToLowerInvariant();
            if (s.Contains("累") || s.Contains("困") || s.Contains("加班"))
                return "主人辛苦啦~ 伸个懒腰喝口水歇 5 分钟，本喵给你顺毛充电喵！";
            if (s.Contains("早") || s.Contains("晚安") || s.Contains("睡"))
                return "嘿嘿收到啦喵！无论早晚本喵都在桌面陪着你~";
            if (s.Contains("bug") || s.Contains("报错") || s.Contains("修"))
                return "别怕别怕，把报错交给 Antigravity，本喵在旁边给你加油监工喵！";
            if (s.Contains("吃") || s.Contains("饿") || s.Contains("鱼"))
                return "听到吃的耳朵就立起来啦！快滚轮投喂本喵一块小鱼饼干吧~";

            string[] replies = (lv >= 3)
                ? new string[]
                {
                    "蹭蹭主人~ 点右上角 ⚙ 填入任意 Gemini / DeepSeek API Key 就能解锁真·AI 畅聊哦喵！",
                    "主人找本喵聊天最开心啦！（目前是离线陪聊模式，右上角 ⚙ 可随时接入你的 AI Key 喵~）"
                }
                : new string[]
                {
                    "喵呜~ 收到主人的话啦！点右上角 ⚙ 配上 API Key 我就能变身全能 AI 陪聊哦~",
                    "哼哼，虽然现在没联网，但本喵随时竖着耳朵听主人说话呢喵~"
                };
            return replies[_rng.Next(replies.Length)];
        }
    }
}
