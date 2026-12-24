using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>
    /// The goal is in one language and the page in another: 首都 is asked for, and the page has Capital. These are the ordinary names of columns and fields, in both. Only used when nothing goes by the very name that was asked for.
    /// </summary>
    static class Tongue
    {
        static readonly string[][] same = @"
name 名称 名字 姓名 名;title 标题 书名 题目 片名;country 国家 国名;capital 首都;population 人口 人口数;area 面积;price 价格 售价 单价 价钱;cost 费用 成本;author 作者;date 日期;release date|released|release 发布日期 发布时间 发行日期;version 版本 版本号;status|state 状态;
type 类型 种类 类别;category 类别 分类;size 大小 尺寸;city 城市;address 地址;phone|telephone|tel 电话;email|e-mail 邮箱 电子邮箱;year 年份 年度 年;month 月份 月;language 语言;currency 货币 币种;rating 评分 评级;score 分数 得分 成绩;rank|position 排名 名次;quantity|qty 数量;amount 金额;total 总计 合计 总数 总额;
description 描述 说明 简介;company 公司;department 部门;role 角色 职位;salary 工资 薪水 薪资;age 年龄;gender|sex 性别;wins 胜 胜场 获胜;losses 负 负场;team|team name 球队 队伍 队名;availability 库存 是否有货 有货情况;stock 库存;license|licence 许可证 许可 协议;location 位置 地点;owner 所有者 拥有者;color|colour 颜色;
weight 重量;height 高度 身高;length 长度;width 宽度;depth 深度;speed 速度;duration 时长 持续时间;time 时间;start|start date 开始日期 开始时间;end|end date 结束日期 结束时间;order 顺序 订单;id 编号;number|no. 编号 号码;code 代码;manager 管理者 管理机构;region 地区 区域;continent 洲 大洲;symbol 符号;tax 税 税费;
publisher 出版社;pages 页数;genre 流派 体裁;director 导演;budget 预算;revenue 收入;profit 利润;temperature 温度 气温;humidity 湿度;distance 距离;abbreviation 缩写;reviews|number of reviews 评论数 评价数;tag|tags 标签 标记;quote|quotation 名言 语录".Split(new[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).Select(l => { int cut = l.IndexOfAny("一乙首名标国人面价费作日发版状类大城地电邮年月语货评分排数金总描公部角工性胜负球库许位所颜重高长宽深速持时开结顺编号代管区洲符税出页流导预收利温湿距缩".ToCharArray()); return cut < 1 ? new string[0] : l.Substring(0, cut).Trim().Split('|').Concat(l.Substring(cut).Split(' ')).Where(x => x.Length > 0).ToArray(); }).Where(l => l.Length > 1).ToArray();

        static string Core(string s) { return Regex.Replace(s, @"\s*[(（].*$|[:：]\s*$", "").Trim().ToLowerInvariant(); }

        /// <summary>A name with every ordinary word in one language: Windows Update and Windows 更新 become the same.</summary>
        static string Plain9(string s)
        {
            s = " " + (s ?? "").ToLowerInvariant() + " "; foreach (var t in Terms9.English) s = Regex.Replace(s, @"(?<![a-z])" + Regex.Escape(t[0]) + @"(?![a-z])", t[1]); foreach (var t in Terms9.All) for (int i = 2; i < t.Length; i++) s = s.Replace(t[i], t[1]); return Regex.Replace(s, @"[^\p{L}\p{N}]+", "");
        }

        /// <summary>Whether two names say the same in two languages.</summary>
        public static bool Twin(string a, string b) { if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b) || a.Length > 60 || b.Length > 60 || a.Any(c => c > 127) == b.Any(c => c > 127)) return false; string x = Plain9(a); return x.Length > 1 && x == Plain9(b); }

        /// <summary>Whether one is the other in the other language.</summary>
        public static bool Same(string a, string b)
        {
            a = Core(a); b = Core(b); if (a.Length == 0 || b.Length == 0 || a.Any(c => c > 127) == b.Any(c => c > 127)) return false; return same.Any(l => l.Contains(a) && l.Contains(b));
        }
    }
}
