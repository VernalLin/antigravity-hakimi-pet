using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace HakimiPet
{
    public class WeatherInfo
    {
        public string City;
        public string TempC;
        public string Desc;
        public string Tip;
        public DateTime UpdatedUtc;
    }

    /// <summary>
    /// 免 API Key 轻量天气客户端（wttr.in JSON，仅在用户开启天气功能后异步低频拉取）。
    /// </summary>
    public static class WeatherClient
    {
        private static WeatherInfo _cached;
        private static bool _fetching;

        public static WeatherInfo Cached { get { return _cached; } }

        public static void FetchAsync(string city, bool force, Action<WeatherInfo> onResult)
        {
            if (!force && _cached != null && (DateTime.UtcNow - _cached.UpdatedUtc).TotalMinutes < 30.0)
            {
                if (onResult != null) onResult(_cached);
                return;
            }
            if (_fetching) return;
            _fetching = true;

            ThreadPool.QueueUserWorkItem(delegate
            {
                WeatherInfo info = null;
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls;
                    string loc = string.IsNullOrEmpty(city) ? "" : Uri.EscapeDataString(city.Trim());
                    string url = "https://wttr.in/" + loc + "?format=j1&lang=zh-cn";
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                    req.Method = "GET";
                    req.UserAgent = "HakimiPet/5.0";
                    req.Timeout = 7000;
                    req.ReadWriteTimeout = 7000;

                    string json;
                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    {
                        json = sr.ReadToEnd();
                    }

                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
                    if (root != null)
                    {
                        string temp = "?";
                        string desc = "晴";
                        string area = string.IsNullOrEmpty(city) ? "本地" : city.Trim();

                        object ccObj;
                        if (root.TryGetValue("current_condition", out ccObj))
                        {
                            object[] arr = ccObj as object[];
                            if (arr != null && arr.Length > 0)
                            {
                                Dictionary<string, object> cur = arr[0] as Dictionary<string, object>;
                                if (cur != null)
                                {
                                    object tObj;
                                    if (cur.TryGetValue("temp_C", out tObj) && tObj != null) temp = tObj.ToString();
                                    string zhDesc = ExtractFirstValue(cur, "lang_zh-cn");
                                    if (string.IsNullOrEmpty(zhDesc)) zhDesc = ExtractFirstValue(cur, "weatherDesc");
                                    if (!string.IsNullOrEmpty(zhDesc)) desc = zhDesc;
                                }
                            }
                        }

                        object naObj;
                        if (string.IsNullOrEmpty(city) && root.TryGetValue("nearest_area", out naObj))
                        {
                            object[] arr = naObj as object[];
                            if (arr != null && arr.Length > 0)
                            {
                                Dictionary<string, object> a0 = arr[0] as Dictionary<string, object>;
                                if (a0 != null)
                                {
                                    string nm = ExtractFirstValue(a0, "areaName");
                                    if (!string.IsNullOrEmpty(nm)) area = nm;
                                }
                            }
                        }

                        string tip = BuildWeatherTip(temp, desc);
                        info = new WeatherInfo
                        {
                            City = area,
                            TempC = temp,
                            Desc = desc,
                            Tip = tip,
                            UpdatedUtc = DateTime.UtcNow
                        };
                        _cached = info;
                    }
                }
                catch
                {
                }
                finally
                {
                    _fetching = false;
                }

                if (onResult != null) onResult(info);
            });
        }

        private static string ExtractFirstValue(Dictionary<string, object> dict, string key)
        {
            object o;
            if (!dict.TryGetValue(key, out o)) return "";
            object[] arr = o as object[];
            if (arr == null || arr.Length == 0) return "";
            Dictionary<string, object> item = arr[0] as Dictionary<string, object>;
            if (item == null) return "";
            object v;
            if (item.TryGetValue("value", out v) && v != null) return v.ToString().Trim();
            return "";
        }

        private static string BuildWeatherTip(string tempStr, string desc)
        {
            string d = (desc ?? "").ToLowerInvariant();
            if (d.Contains("雨") || d.Contains("rain") || d.Contains("drizzle") || d.Contains("shower"))
                return "外面在下雨，出门记得带伞喵~";
            if (d.Contains("雪") || d.Contains("snow"))
                return "下雪啦，注意防滑保暖喵~";
            int t;
            if (int.TryParse(tempStr, out t))
            {
                if (t <= 6) return "今天好冷呀，多穿点别冻着喵~";
                if (t >= 31) return "天气好热，记得多喝水开空调喵~";
            }
            return "天气不错，祝主人今天心情愉快喵~";
        }
    }
}
