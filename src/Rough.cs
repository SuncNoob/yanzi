using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>Where a script will stumble over the files that it reads: cells that are no plain numbers, an invisible mark in front of the first heading, another encoding than it asks for. The error that it reports is only the first of them.</summary>
    static class Rough
    {
        static readonly Regex runs = new Regex(@"\.(?:pyw?|ps1|psm1|js|mjs|ts|vbs|vba|bas|bat|cmd|sh|rb?|php|lua|pl|java|cs|go|ahk|sql)$", RegexOptions.IgnoreCase), quoted = new Regex(@"[""'`](?<f>[^""'`\r\n*?<>|]{1,160}\.(?:csv|tsv|txt|xlsx?|json|xml|ini|cfg|conf|ya?ml|log|md|html?))[""'`]", RegexOptions.IgnoreCase), bare = new Regex(@"(?<![^\s=(,<>])(?<f>[^\s""'`*?<>|=(),;&]{1,120}\.(?:csv|tsv|txt|xlsx?|json|xml|ini|cfg|log))(?![\w.])", RegexOptions.IgnoreCase);
        static readonly Regex plain = new Regex(@"^[+-]?\d+(?:\.\d+)?$"), number = new Regex(@"^[¥￥$€]?\s*[+-]?[\d０-９][\d０-９,，]*(?:[.．][\d０-９]+)?\s*(?:%|％|万|亿|元|块|件|个|天|日|小时|分钟|分|秒|[kKmc]?[gGmM]|斤|公斤|千克|米|次|人|盒|箱|包|瓶|册|本|张|份|条|台|支|双|套|页)?$");

        /// <summary>Whether this file is something that runs.</summary>
        internal static bool Runs(string path) { return path != null && runs.IsMatch(path); }

        /// <summary>The files a script names that are there: beside it, or where it says. Four at most.</summary>
        internal static List<string> Uses(string code, string script)
        {
            var o = new List<string>(); string dir = Path.GetDirectoryName(script); if (dir == null) return o; string text = code ?? ""; var found = quoted.Matches(text).Cast<Match>().ToList(); if (Regex.IsMatch(script, @"\.(?:bat|cmd|sh|ps1)$", RegexOptions.IgnoreCase)) found.AddRange(bare.Matches(text).Cast<Match>());
            foreach (var m in found.OrderBy(x => x.Index))
            {
                string f = Regex.Replace(m.Groups["f"].Value.Trim(), @"^(?:%~dp0|%cd%|\$PSScriptRoot|\$PWD|\.)[\\/]?", "", RegexOptions.IgnoreCase).Replace('/', '\\').Replace(@"\\", @"\"); if (f.Length == 0 || f.IndexOfAny(Path.GetInvalidPathChars()) >= 0) continue;
                try { string full = Path.GetFullPath(Path.Combine(dir, f)); var i = new FileInfo(full); if (i.Exists && i.Length <= 3000000 && !string.Equals(full, script, StringComparison.OrdinalIgnoreCase) && !o.Contains(full, StringComparer.OrdinalIgnoreCase)) o.Add(full); } catch (ArgumentException) { } catch (NotSupportedException) { } catch (IOException) { } catch (UnauthorizedAccessException) { }
                if (o.Count == 4) break;
            } return o;
        }

        /// <summary>What there is to know about a file before a script reads it. text: what stands in it, as it was read here.</summary>
        internal static List<string> Of(string script, string path, string text)
        {
            var o = new List<string>(); string name = "「" + Path.GetFileName(path) + "」"; bool python = Regex.IsMatch(script ?? "", @"\.pyw?$", RegexOptions.IgnoreCase), sheet = Regex.IsMatch(path, @"\.xlsx?$", RegexOptions.IgnoreCase); if (!sheet) { string how = Spelt(path); if (how == "BOM") o.Add(name + "是 UTF-8，开头带 BOM" + (python ? "：Python 里写 encoding='utf-8-sig'。写成 'utf-8'，第一列的名字前面会多一个看不见的字符，按列名就取不到它" : "")); else if (how != null) o.Add(name + "是 " + how + (python ? "；Windows 上 Python 的 open() 不写 encoding 就按 GBK 读" : "")); }
            bool list; var rows = Sheets.Parse((text ?? "").Trim('\n'), out list); if (rows == null || list || rows.Count < 2) return o; int from = rows[0].All(c => c.Length > 0 && !number.IsMatch(c.Trim())) ? 1 : 0;
            for (int i = 0; i < rows[0].Length; i++)
            {
                var cells = rows.Skip(from).Select(r => r[i].Trim()).ToList(); var full = cells.Where(c => c.Length > 0).ToList(); if (full.Count < 2 || full.Count(c => number.IsMatch(c)) * 2 < full.Count) continue; string of = name + "的" + (from == 1 ? "「" + rows[0][i].Trim() + "」" : "第 " + (i + 1) + " ") + "列";
                var odd = full.Where(c => !plain.IsMatch(c)).ToList(); int none = cells.Count - full.Count; if (odd.Count == 0 && none == 0) continue; var why = new List<string>(); if (odd.Count > 0) why.Add("有 " + odd.Count + " 格不是光秃秃的数：" + string.Join("", odd.Distinct().Take(3).Select(c => "「" + (c.Length > 20 ? c.Substring(0, 20) + "…" : c) + "」")) + (odd.Any(c => Regex.IsMatch(c, @"\d[,，]\d")) ? "（带千分位逗号）" : "")); if (none > 0) why.Add("有 " + none + " 格是空的"); o.Add(of + string.Join("，", why) + (python ? "。float()、int() 直接转会报错" : "。直接当数字转会出错"));
            } return o;
        }

        /// <summary>How the letters of a file are written down: BOM, UTF-8 or GBK. Null when it has only plain ones.</summary>
        static string Spelt(string path)
        {
            try
            {
                byte[] b = File.ReadAllBytes(path); if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) return "BOM"; if (b.Length >= 2 && (b[0] == 0xFF && b[1] == 0xFE || b[0] == 0xFE && b[1] == 0xFF)) return "UTF-16"; if (b.All(x => x < 128)) return null;
                try { new UTF8Encoding(false, true).GetString(b); return "UTF-8，没有 BOM"; } catch (DecoderFallbackException) { return "GBK"; }
            }
            catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; }
        }
    }
}
