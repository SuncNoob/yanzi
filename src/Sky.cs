using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Yanzi
{
    /// <summary>The weather of a place, day by day for two weeks, asked for where the forecast comes from and not on a page full of advertisements. In China from the Chinese service, elsewhere, or when that does not answer, from Open-Meteo.</summary>
    static class Sky
    {
        static readonly Regex asked = new Regex(@"^(?:\d{1,2}天)?(?<a>.{0,14}?)\s*的?(?:天气预报|天气|气温|温度|预报|weather)\s*(?<b>.{0,14}?)$", RegexOptions.IgnoreCase), days = new Regex(@"今天|明天|后天|大后天|昨天|这周末?|下周末?|周末|本周|最近|未来|接下来|这几天|近期|现在|当前|实时|\d{1,2}\s*(?:天|日|月|号|小时)|[一两三四五六七十]天|的|预报|情况|怎么样|如何|[\s，,、：:\-/\d]");
        /// <summary>"天气 哈尔滨" or "哈尔滨天气": the place, "" when none is named, null when it is about something else.</summary>
        public static string Asked(string what) { var m = asked.Match((what ?? "").Trim().Trim('「', '」', '"')); if (!m.Success || what.IndexOfAny("\\{}<>?&=".ToCharArray()) >= 0) return null; Func<string, string> bare = x => Regex.Replace(days.Replace(x, "\n"), @"\n+", "\n").Trim('\n'); string a = bare(m.Groups["a"].Value), b = bare(m.Groups["b"].Value); return a.Length > 0 && b.Length > 0 || a.Contains("\n") || b.Contains("\n") || (a + b).Length > 8 ? null : a + b; }

        internal static string Get(string url, string from, CancellationToken stop)
        {
            var q = (HttpWebRequest)WebRequest.Create(url); q.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)"; q.Timeout = 5000; q.ReadWriteTimeout = 5000; q.AutomaticDecompression = DecompressionMethods.GZip; if (from != null) q.Referer = from; try { using (stop.Register(q.Abort)) using (var a = q.GetResponse()) using (var r = new System.IO.StreamReader(a.GetResponseStream(), Encoding.UTF8)) return r.ReadToEnd(); } catch (WebException) { stop.ThrowIfCancellationRequested(); return null; } catch (System.IO.IOException) { stop.ThrowIfCancellationRequested(); return null; } catch (System.IO.InvalidDataException) { return null; }
        }
        internal static object Read(string json) { try { return json == null ? null : new JavaScriptSerializer { MaxJsonLength = 4000000 }.DeserializeObject(json); } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } }
        internal static object In(object o, params string[] way) { foreach (var w in way) { var d = o as Dictionary<string, object>; if (d == null || !d.TryGetValue(w, out o)) return null; } return o; }
        internal static string Said(object o, params string[] way) { return Convert.ToString(In(o, way), CultureInfo.InvariantCulture) ?? ""; }
        static readonly string[] week = { "日", "一", "二", "三", "四", "五", "六" };
        static string Day(DateTime d) { int far = (int)(d.Date - DateTime.Today).TotalDays; return d.ToString("yyyy-MM-dd") + " 周" + week[(int)d.DayOfWeek] + (far == 0 ? "（今天）" : far == 1 ? "（明天）" : far == 2 ? "（后天）" : ""); }

        /// <summary>The places that carry the name: number, name, province.</summary>
        internal static List<string[]> Places(string js, string name)
        {
            var o = new List<string[]>(); string bare = Regex.Replace(name, "(?:市|县|区)$", ""); foreach (Match m in Regex.Matches(js ?? "", @"""ref""\s*:\s*""(?<id>101\d{6})~[^~""]*~(?<n>[^~""]*)~[^~""]*~(?<up>[^~""]*)~[^""]*~(?<p>[^~""]*)""")) { string n = m.Groups["n"].Value; if (n == name || n == bare || Regex.Replace(n, "(?:市|县|区)$", "") == bare) o.Add(new[] { m.Groups["id"].Value, n, m.Groups["p"].Value }); } return o;
        }

        /// <summary>Two weeks from the Chinese service.</summary>
        internal static Stock Here(string json, string name, string more)
        {
            var o = Read(json); var all = In(o, "data", "forecast") as object[]; if (all == null || all.Length == 0) return null; var b = new StringBuilder("日期,天气,最低,最高,风,空气质量指数\n"); int n = 0; foreach (var x in all) { DateTime d; if (!DateTime.TryParseExact(Said(x, "ymd"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) || d < DateTime.Today) continue; Func<string, string> bare = k => Regex.Match(Said(x, k), @"-?\d+").Value + "℃"; b.Append(Day(d)).Append(',').Append(Said(x, "type")).Append(',').Append(bare("low")).Append(',').Append(bare("high")).Append(',').Append(Said(x, "fx")).Append(Said(x, "fl")).Append(',').Append(Said(x, "aqi")).Append('\n'); n++; } if (n == 0) return null;
            var s = new Stock { Title = "天气预报：" + name + "，" + n + " 天（中国天气网的数据，" + Said(o, "cityInfo", "updateTime") + " 更新）", Text = b.ToString(), Address = "http://t.weather.itboy.net" }; s.Sure.Add(name + "现在 " + Said(o, "data", "wendu") + "℃，湿度 " + Said(o, "data", "shidu") + "，空气" + Said(o, "data", "quality")); if (more != null) s.Sure.Add(more); return s;
        }

        static string Kind(int c) { return c == 0 ? "晴" : c <= 2 ? "少云" : c == 3 ? "阴" : c <= 48 ? "雾" : c <= 57 ? "毛毛雨" : c <= 61 ? "小雨" : c <= 63 ? "中雨" : c == 65 ? "大雨" : c <= 67 ? "冻雨" : c <= 71 ? "小雪" : c <= 73 ? "中雪" : c <= 77 ? "大雪" : c <= 80 ? "阵雨" : c <= 82 ? "大阵雨" : c <= 86 ? "阵雪" : "雷雨"; }
        /// <summary>The same for any place in the world.</summary>
        static Stock There(string name, string land, CancellationToken stop)
        {
            var g = In(Read(Get("https://geocoding-api.open-meteo.com/v1/search?count=10&language=zh&name=" + Uri.EscapeDataString(name), null, stop)), "results") as object[]; if (g == null || g.Length == 0) return null; if (land != null && g.Any(x => Said(x, "country") == land)) g = g.Where(x => Said(x, "country") == land).ToArray(); var at = g.OrderByDescending(x => { double p; return double.TryParse(Said(x, "population"), NumberStyles.Any, CultureInfo.InvariantCulture, out p) ? p : 0; }).First();
            var o = Read(Get("https://api.open-meteo.com/v1/forecast?daily=weather_code,temperature_2m_min,temperature_2m_max,precipitation_probability_max,wind_speed_10m_max&current=temperature_2m,relative_humidity_2m&timezone=auto&forecast_days=14&latitude=" + Said(at, "latitude") + "&longitude=" + Said(at, "longitude"), null, stop)); return Afar(o, Said(at, "name") + "（" + Said(at, "country") + "）");
        }
        internal static Stock Afar(object o, string name)
        {
            var d = In(o, "daily") as Dictionary<string, object>; if (d == null) return null; Func<string, object[]> row = k => { object v; return d.TryGetValue(k, out v) ? v as object[] ?? new object[0] : new object[0]; }; var t = row("time"); var b = new StringBuilder("日期,天气,最低,最高,下雨下雪的可能,最大风速\n"); int n = 0; Func<string, int, string> cell = (k, i) => { var r = row(k); double v; return i < r.Length && r[i] != null && double.TryParse(Convert.ToString(r[i], CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out v) ? Math.Round(v).ToString("0", CultureInfo.InvariantCulture) : ""; };
            for (int i = 0; i < t.Length; i++) { DateTime day; string kind = cell("weather_code", i); if (kind.Length == 0 || !DateTime.TryParseExact(Convert.ToString(t[i]), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day)) continue; b.Append(Day(day)).Append(',').Append(Kind(int.Parse(kind))).Append(',').Append(cell("temperature_2m_min", i)).Append("℃,").Append(cell("temperature_2m_max", i)).Append("℃,").Append(cell("precipitation_probability_max", i)).Append("%,").Append(cell("wind_speed_10m_max", i)).Append(" 公里/小时\n"); n++; } if (n == 0) return null;
            var s = new Stock { Title = "天气预报：" + name + "，" + n + " 天（Open-Meteo 的数据，日期是当地的）", Text = b.ToString(), Address = "https://open-meteo.com" }; string now = Said(o, "current", "temperature_2m"); if (now.Length > 0) s.Sure.Add(name + "现在 " + now + "℃"); return s;
        }

        static readonly Regex land9 = new Regex("^(?<p>北京|天津|上海|重庆|河北|山西|辽宁|吉林|黑龙江|江苏|浙江|安徽|福建|江西|山东|河南|湖北|湖南|广东|海南|四川|贵州|云南|陕西|甘肃|青海|台湾|内蒙古|广西|西藏|宁夏|新疆|香港|澳门)(?:省|市|自治区)?\\s*(?<n>.{2,})$");
        static readonly Dictionary<string, KeyValuePair<DateTime, Stock>> known = new Dictionary<string, KeyValuePair<DateTime, Stock>>();
        /// <summary>The forecast for a place. No place: for where this computer goes online.</summary>
        public static Stock Of(string place, CancellationToken stop)
        {
            const string from = "http://www.weather.com.cn/"; place = (place ?? "").Trim(); lock (known) { KeyValuePair<DateTime, Stock> k; if (known.TryGetValue(place, out k) && DateTime.Now - k.Key < TimeSpan.FromMinutes(20)) return new Stock { Title = k.Value.Title, Text = k.Value.Text, Address = k.Value.Address, Sure = k.Value.Sure.ToList() }; }
            string name = place, id = null, more = null, abroad = null, land = null; if (place.Length == 0) { var m = Regex.Match(Get("http://wgeo.weather.com.cn/ip/", from, stop) ?? "", @"id=""(\d{9})"".*?addr=""([^""]+)"""); if (!m.Success) throw new Miss("不知道他在哪个城市。写 read 天气 城市名 为 {甲}；他没说过城市就先问他"); id = m.Groups[1].Value; name = m.Groups[2].Value.Split(',').Last(); more = "他没说城市，这是按这台电脑上网的地方（" + name + "）查的，答的时候说一声"; }
            else { var up = land9.Match(place); string bare = up.Success ? up.Groups["n"].Value : place, js = Get("http://toy1.weather.com.cn/search?cityname=" + Uri.EscapeDataString(bare), from, stop); var all = Places(js, bare); if (up.Success && all.Any(x => x[2].StartsWith(up.Groups["p"].Value, StringComparison.Ordinal))) all.RemoveAll(x => !x[2].StartsWith(up.Groups["p"].Value, StringComparison.Ordinal)); if (all.Count == 0) { var far = Regex.Match(js ?? "", @"""ref""\s*:\s*""10[2-9]\d{6}~(?<e>[^~""]+)~" + Regex.Escape(place) + @"~[^""]*~(?<l>[^~""]+)"""); if (far.Success) { abroad = far.Groups["e"].Value; land = far.Groups["l"].Value; } } if (all.Count > 0) { id = all[0][0]; name = all[0][1]; var same = all.Where(x => x[2] != all[0][2]).Select(x => x[2] + x[1]).Distinct().ToList(); if (same.Count > 0) more = "这是" + all[0][2] + "的" + all[0][1] + "。同名的还有 " + string.Join("、", same.Take(4)) + "，他说的要是那边，写 read 天气 省名加地名"; } }
            Stock s = id == null ? null : Here(Get("http://t.weather.itboy.net/api/weather/city/" + id, null, stop), name, more); if (s == null) { s = There(abroad ?? (name.Length > 0 ? name : place), land, stop); if (s != null && more != null) s.Sure.Add(more); } if (s == null) throw new Miss("查不到「" + place + "」的天气：地名写成城市或区县的名字再试一次，不行就 search"); lock (known) known[place] = new KeyValuePair<DateTime, Stock>(DateTime.Now, new Stock { Title = s.Title, Text = s.Text, Address = s.Address, Sure = s.Sure.ToList() }); return s;
        }
    }
}
