# -*- coding: utf-8 -*-
"""生成性格对照 xlsx：

  Sheet1 「输入源」    PM 把性格算成 10 维向量的全部来源 + 我们的实现状态
  Sheet2 「行为触发」  PM 的性格在什么条件下触发什么行为（两层里的第二层）
  Sheet3 「汇总」      两层结构、条数、我们与 PM 的差距

数据全部来自 PersonalityMatters v1.0.0.3 反编译源码，阈值逐条照抄，未改一位小数。
"""
import os
import sys
import math
import unicodedata
from openpyxl import Workbook
from openpyxl.styles import Font, PatternFill, Alignment, Border, Side
from openpyxl.utils import get_column_letter

DIMS = ["好战", "守成", "劫掠", "外交", "经营", "社交", "武力", "冒险", "忠诚", "仁慈"]
KEYS = ["Aggression", "Defensiveness", "Raiding", "Diplomacy", "Economy",
        "Social", "Combat", "RiskTaking", "Loyalty", "Mercy"]

HEAD_FILL = PatternFill("solid", fgColor="1F4E78")
HEAD_FONT = Font(color="FFFFFF", bold=True, size=10)
GROUP_FILL = PatternFill("solid", fgColor="DDEBF7")
TODO_FILL = PatternFill("solid", fgColor="FFF2CC")
DONE_FILL = PatternFill("solid", fgColor="E2EFDA")
SKIP_FILL = PatternFill("solid", fgColor="F2F2F2")
LAYER_A = PatternFill("solid", fgColor="FCE4D6")   # 改队伍
LAYER_B = PatternFill("solid", fgColor="FFF2CC")   # 改数值
LAYER_C = PatternFill("solid", fgColor="E8F0FB")   # 只算分
LAYER_D = PatternFill("solid", fgColor="F2F2F2")   # 玩家/UI
THIN = Side(style="thin", color="BFBFBF")
BORDER = Border(left=THIN, right=THIN, top=THIN, bottom=THIN)


def _units(s):
    """按显示宽度折算：中日韩全角 = 2，其余 = 1。"""
    u = 0
    for ch in str(s):
        u += 2 if unicodedata.east_asian_width(ch) in ("W", "F") else 1
    return u


def fit_height(ws, row_idx, texts, widths, base=12.6, pad=5, minh=15.0):
    """openpyxl 不会自动撑行高，按内容行数算一个合适的值。"""
    lines = 1
    for t, w in zip(texts, widths):
        if t is None:
            continue
        cap = max(4, int(w) - 1)
        n = 0
        for para in str(t).split("\n"):
            n += max(1, math.ceil(_units(para) / cap))
        lines = max(lines, n)
    ws.row_dimensions[row_idx].height = min(409.0, max(minh, lines * base + pad))

rows = []


def add(cat, source, cond, vec, status, note=""):
    r = {"分类": cat, "来源": source, "触发条件": cond, "状态": status, "说明": note}
    for k, d in zip(KEYS, DIMS):
        r[d] = vec.get(k, 0.0)
    rows.append(r)


# ---- 1. 原版 5 特质（正/负模板，等级 × 0.5）----
base = [
    ("勇气 Valor +", {"Aggression": 0.30, "RiskTaking": 0.25, "Combat": 0.10, "Defensiveness": -0.10}),
    ("勇气 Valor −", {"Defensiveness": 0.30, "RiskTaking": -0.20, "Aggression": -0.10}),
    ("仁慈 Mercy +", {"Mercy": 0.30, "Social": 0.20, "Raiding": -0.30, "Economy": -0.10}),
    ("仁慈 Mercy −", {"Raiding": 0.30, "Mercy": -0.30, "Combat": 0.10, "Social": -0.10}),
    ("荣誉 Honor +", {"Loyalty": 0.30, "Social": 0.20, "Diplomacy": 0.15, "Raiding": -0.15}),
    ("荣誉 Honor −", {"Diplomacy": 0.20, "Loyalty": -0.30, "Raiding": 0.15, "Economy": 0.10}),
    ("慷慨 Generosity +", {"Social": 0.30, "Loyalty": 0.20, "Aggression": 0.10, "Economy": -0.20}),
    ("慷慨 Generosity −", {"Economy": 0.30, "Social": -0.20, "Loyalty": -0.10, "Aggression": -0.10}),
    ("算计 Calculating +", {"Defensiveness": 0.20, "Economy": 0.20, "Diplomacy": 0.20, "RiskTaking": -0.20}),
    ("算计 Calculating −", {"RiskTaking": 0.25, "Aggression": 0.15, "Economy": -0.10, "Diplomacy": -0.10}),
]
for name, vec in base:
    add("1 原版特质", name, "等级 > 0 用正模板，< 0 用负模板，乘数 = 等级 × 0.5（最高 2 级 → ×1.0）",
        vec, "已实现", "与 PM 完全一致（同一套模板、同一个 ×0.5）")

# ---- 2. 技能 / 倾向特质（只判有无）----
skills = [
    ("Commander（指挥）", {"Combat": 0.15, "Loyalty": 0.05, "Social": 0.05}),
    ("Siegecraft（攻城）", {"Aggression": 0.10, "Defensiveness": 0.10, "Combat": 0.10}),
    ("ScoutSkills（侦察）", {"Combat": 0.08, "RiskTaking": 0.08, "Raiding": 0.05}),
    ("Surgery（医术）", {"Mercy": 0.10, "Economy": 0.05, "Defensiveness": 0.05}),
    ("RogueSkills（匪道）", {"Raiding": 0.10, "Diplomacy": 0.05, "Economy": 0.08, "Loyalty": -0.05}),
    ("SergeantCommandSkills（军士）", {"Combat": 0.10, "Loyalty": 0.08, "Defensiveness": 0.05}),
    ("Trader（经商）", {"Economy": 0.15, "Diplomacy": 0.08, "Social": 0.05}),
    ("Thug（恶棍）", {"Aggression": 0.15, "Raiding": 0.10, "Mercy": -0.05}),
    ("Smuggler（走私）", {"Economy": 0.10, "Diplomacy": 0.05, "Loyalty": -0.05}),
    ("NavalSoldier（水兵）", {"Combat": 0.05, "RiskTaking": 0.05}),
]
for name, vec in skills:
    add("2 技能特质", name, "GetTraitLevel > 0（只判有无，不加权）", vec, "已实现", "同 PM")

# ---- 3. 性格倾向 Persona ----
persona = [
    ("PersonaCurt（生硬）", {"Social": -0.20, "Diplomacy": -0.10, "Loyalty": 0.05}),
    ("PersonaEarnest（诚恳）", {"Loyalty": 0.10, "Social": 0.10, "Diplomacy": 0.05}),
    ("PersonaIronic（讥讽）", {"Diplomacy": 0.05, "Social": 0.05, "Loyalty": -0.05}),
    ("PersonaSoftspoken（温和）", {"Social": 0.15, "Mercy": 0.10, "Aggression": -0.05}),
]
for name, vec in persona:
    add("3 性格倾向", name, "GetTraitLevel > 0", vec, "已实现", "同 PM")

# ---- 4. 政体 ----
gov = [
    ("Egalitarian（平等）", {"Social": 0.15, "Mercy": 0.10, "Loyalty": 0.05, "Economy": -0.05}),
    ("Oligarchic（寡头）", {"Economy": 0.15, "Diplomacy": 0.08, "Social": -0.05}),
    ("Authoritarian（威权）", {"Aggression": 0.10, "Loyalty": 0.10, "Social": -0.10, "Mercy": -0.05}),
]
for name, vec in gov:
    add("4 政体", name, "GetTraitLevel > 0", vec, "已实现", "同 PM")

# ---- 5. 28 个 pm_* 自定义特质 ----
pm = [
    ("pm_strategist 战略家", {"Combat": 0.4, "Defensiveness": 0.1, "Diplomacy": 0.1, "Economy": 0.05}),
    ("pm_berserker 狂战士", {"Aggression": 0.4, "Combat": 0.2, "RiskTaking": 0.3, "Defensiveness": -0.2, "Economy": -0.1, "Mercy": -0.1}),
    ("pm_defender 守将", {"Defensiveness": 0.4, "Loyalty": 0.15, "Aggression": -0.1, "Combat": 0.1}),
    ("pm_diplomat 外交家", {"Diplomacy": 0.4, "Social": 0.2, "Aggression": -0.2, "Economy": 0.1}),
    ("pm_conqueror 征服者", {"Aggression": 0.35, "RiskTaking": 0.2, "Loyalty": -0.2, "Economy": 0.1, "Combat": 0.1}),
    ("pm_guardian 守护者", {"Defensiveness": 0.2, "Loyalty": 0.3, "Mercy": 0.2, "Aggression": -0.1, "Social": 0.1}),
    ("pm_raider 掠夺者", {"Raiding": 0.4, "Aggression": 0.15, "Economy": 0.15, "Defensiveness": -0.1, "Mercy": -0.15}),
    ("pm_tactician 战术家", {"Combat": 0.3, "RiskTaking": 0.15, "Diplomacy": 0.1, "Defensiveness": 0.05}),
    ("pm_coward 懦夫", {"Defensiveness": 0.2, "RiskTaking": -0.4, "Aggression": -0.2, "Combat": -0.1, "Loyalty": -0.1}),
    ("pm_legend 传奇", {"Aggression": 0.15, "Defensiveness": 0.15, "Diplomacy": 0.15, "Economy": 0.15, "Social": 0.15, "Combat": 0.25, "RiskTaking": 0.1, "Loyalty": 0.1, "Mercy": 0.1, "Raiding": 0.05}),
    ("pm_schemer 阴谋家", {"Diplomacy": 0.3, "Loyalty": -0.3, "Raiding": 0.1, "Economy": 0.15, "RiskTaking": 0.1}),
    ("pm_ironwill 铁意志", {"Combat": 0.2, "Loyalty": 0.2, "RiskTaking": 0.15, "Defensiveness": 0.1}),
    ("pm_ruthless 冷酷", {"Raiding": 0.2, "Mercy": -0.3, "Aggression": 0.15, "Social": -0.15, "Combat": 0.05}),
    ("pm_benevolent 仁厚", {"Mercy": 0.3, "Social": 0.3, "Economy": -0.1, "Loyalty": 0.1, "Diplomacy": 0.1}),
    ("pm_ambitious 野心", {"Aggression": 0.2, "RiskTaking": 0.2, "Loyalty": -0.2, "Economy": 0.1, "Diplomacy": 0.05}),
    ("pm_loyalguard 忠卫", {"Loyalty": 0.4, "Defensiveness": 0.15, "Mercy": 0.15, "Social": 0.1, "Aggression": -0.05}),
    ("pm_miser 守财奴", {"Economy": 0.4, "Social": -0.2, "Aggression": -0.1, "Loyalty": -0.1, "Defensiveness": 0.1}),
    ("pm_veteran 老兵", {"Combat": 0.2, "Defensiveness": 0.1, "Economy": 0.1, "Loyalty": 0.1, "RiskTaking": -0.05}),
    ("pm_paranoid 多疑", {"Defensiveness": 0.25, "Diplomacy": -0.25, "Loyalty": -0.15, "Social": -0.15, "RiskTaking": -0.1, "Aggression": 0.05}),
    ("pm_heroic 英雄", {"Social": 0.3, "Aggression": 0.15, "RiskTaking": 0.15, "Loyalty": 0.1, "Economy": -0.15, "Mercy": 0.1}),
    ("pm_hesitant 犹豫", {"Defensiveness": 0.25, "Aggression": -0.25, "RiskTaking": -0.3, "Combat": -0.1, "Diplomacy": 0.05}),
    ("pm_devoted 虔诚", {"Loyalty": 0.45, "Defensiveness": 0.1, "Mercy": 0.1, "Social": 0.1, "Aggression": -0.05, "Raiding": -0.1}),
    ("pm_just 公正", {"Mercy": 0.3, "Loyalty": 0.2, "Social": 0.2, "Diplomacy": 0.15, "Raiding": -0.35, "Aggression": -0.05, "Economy": -0.05}),
    ("pm_chivalrous 骑士", {"Mercy": 0.2, "Social": 0.15, "Aggression": 0.15, "RiskTaking": 0.2, "Loyalty": 0.1, "Raiding": -0.15, "Combat": 0.1}),
    ("pm_vengeful 记仇", {"Aggression": 0.25, "RiskTaking": 0.15, "Mercy": -0.25, "Loyalty": -0.1, "Social": -0.1, "Combat": 0.1}),
    ("pm_grateful 感恩", {"Loyalty": 0.25, "Social": 0.2, "Mercy": 0.15, "Defensiveness": 0.1, "Aggression": -0.05}),
    ("pm_traitor 叛徒", {"Loyalty": -0.45, "Diplomacy": 0.15, "Raiding": 0.1, "Aggression": 0.1, "Social": -0.15, "Mercy": -0.1, "RiskTaking": 0.15}),
    ("pm_spymaster 谍王", {"Diplomacy": 0.25, "Economy": 0.15, "Social": 0.1, "Loyalty": -0.15, "Raiding": 0.05, "RiskTaking": 0.1, "Combat": 0.05}),
]
# 中文名一律用 PM 官方译名（PMLocalization 的 _terms 表），不要自己翻
ZH_OFFICIAL = {
    "pm_strategist": "战略家", "pm_berserker": "莽夫", "pm_defender": "防御大师",
    "pm_diplomat": "外交家", "pm_conqueror": "征服者", "pm_guardian": "守护者",
    "pm_raider": "掠夺者", "pm_tactician": "战术家", "pm_coward": "懦夫",
    "pm_legend": "传奇", "pm_schemer": "阴谋家", "pm_ironwill": "钢铁意志",
    "pm_ruthless": "冷酷", "pm_benevolent": "仁厚", "pm_ambitious": "野心家",
    "pm_loyalguard": "忠诚卫士", "pm_miser": "守财奴", "pm_veteran": "老兵",
    "pm_paranoid": "多疑", "pm_heroic": "豪爽", "pm_hesitant": "犹豫",
    "pm_devoted": "忠诚", "pm_just": "公正无私", "pm_chivalrous": "侠义",
    "pm_vengeful": "复仇者", "pm_grateful": "报恩者", "pm_traitor": "叛徒",
    "pm_spymaster": "间谍大师",
}
pm = [(ZH_OFFICIAL[n.split(" ")[0]] + " " + n.split(" ")[0], v) for (n, v) in pm]

for name, vec in pm:
    add("5 自定义特质 pm_*", name, "随机分配：领主固定 2 个，再按概率 +1~2 个；士兵/同伴 1~2 个",
        vec, "已实现（确定性抽取）", "数值照抄 PM；分配改为 StringId 哈希：双端一致、不占存档、不用同步")

# ---- 6. 其它 ----
add("6 抖动", "StringId FNV-1a 确定性抖动", "每个英雄固定值，范围约 ±1，按系数注入 5 个维度",
    {"Aggression": 0.08, "Defensiveness": -0.05, "RiskTaking": 0.06, "Mercy": -0.04, "Loyalty": 0.03},
    "我方特有", "PM 没有抖动；我们用它让同特质组合的英雄也有差异")
add("7 玩家性格", "PlayerPersonality（Compassion / Aggression / Calculating）", "只对 Hero.MainHero 生效",
    {}, "不搬", "PM 的玩家三维，专用服务器没有 MainHero；且属于 C 组（玩家红利）")


# ============================================================================
# Sheet2「行为触发」：性格不只是乘数，还会在特定条件下直接改变队伍走向
# ============================================================================
# 列：层 / 行为 / 触发时机 / 性格条件（原文阈值）/ PM 执行的动作 / 频率·上限 / 大地图可见 / 我们状态 / 说明
BEHAVIORS = [
    # ---------------- A 层：真的改变大地图队伍走向 ----------------
    ("A 改队伍", "驰援友军 ReinforceAlly",
     "AI 重算主动性时（DefaultMobilePartyAIModel.GetBestInitiativeBehavior 的 postfix）",
     "有 pm_chivalrous　或　忠诚 Loyalty > 0.35",
     "在自己半径 60 内找「同阵营、正在打 MapEvent」的队伍 → SetMoveGoToPoint(它位置)，并把主动性覆盖成 GoToPoint / 分数 1.5",
     "每队 6 游戏小时冷却；全球每 tick 最多 3 队；强度须 ≥ 0.5",
     "是（队伍改道去救）", "已搬",
     "四种「冲动」里唯一救别人的。注意有个隐藏门槛：Evaluate 用 忠诚>0.35 就能选中，但 CanDrive 还要求强度 ≥0.5，"
     "所以不带侠义特质时实际要 忠诚 ≥0.5 才会动。（2026-11-26 已按 PM 对齐：pm_chivalrous 或 忠诚 ≥0.5，半径 60，"
     "用原版空间索引找目标，SetMoveGoToPoint）"),

    ("A 改队伍", "追击宿敌 RevengeRival",
     "同上",
     "有 pm_vengeful　或　好战 Aggression > 0.45",
     "在自己半径 50 内找「交战方、且与自己有恩怨记录(HasHarmRecord)」的队伍 → SetMoveEngageParty(主动开战)",
     "同上", "是（队伍主动扑上去）", "已搬",
     "原版 AsReasonForEnmity 只把恩怨用在领主对话里，PM 这一档才真正喂给 AI。2026-11-26 补了 MemoryStore.GetHarm（只算负记录、不和好感平均）当「有仇」的判据：pm_vengeful 或 好战 >0.45 + 半径 50 内有仇的敌方领主就扑上去；同时记忆层加了「复仇誓言」（积怨 >=0.35 立一次，百科显示「X 发誓要报复 Y」）"),

    ("A 改队伍", "扑杀弱敌 HuntWeakParty",
     "同上",
     "有 pm_ruthless　或　劫掠 Raiding > 0.4",
     "半径 45 内找交战方，条件：自己健康人数 ≥30、对方健康人数 < 自己的一半 → SetMoveEngageParty",
     "同上", "是", "已搬",
     "我们改成了「好战>0.5 或 劫掠>0.4」、半径 80（PM 是 45）。阈值放宽是因为我们的向量分布不同"),

    ("A 改队伍", "回防老家 DefendHomeland",
     "同上",
     "有 pm_coward　或　守成 Defensiveness > 0.45",
     "老家 OwnerClan == 自己家族，且离老家距离 > 30　→　SetMoveGoToSettlement(老家)；**老家正在被围时反而不驱动**",
     "同上", "是（队伍往回走）", "已搬（条件已对齐）",
     "两个条件要分清：「离家 > 30」是**触发**条件，「老家被围」是**排除**条件（PM 在 IsStillValid 和 switch 里各挡一次）。"
     "我们最早把 IsThreatened 当成了触发条件，方向正好相反 —— 触发率远低于 PM，2026-11-26 已改成 PM 的写法。"
     "另外 PM 的档位顺序是 驰援 → 宿敌 → 扑杀 → 回防，先命中先生效"),

    ("A 改队伍", "战斗结算·处决俘虏",
     "MapEventEnded（每场战斗一次，有重入锁）",
     "有 pm_ruthless　或　仁慈向 Mercy ≤ −0.15",
     "概率 = 0.3 +0.2(冷酷) +0.15(仁慈≤−1) +0.15(向量≤−0.15) +0.1(攻城)，封顶 0.8 → KillCharacterAction.ApplyByExecutionAfterMapEvent（真的把领主杀了）",
     "每场战斗、逐队独立掷骰", "是（领主死亡）", "未搬",
     "这是 PM 里影响最大的一条：拦下来能少死很多领主。也是最容易把联机搞乱的一条"),

    ("A 改队伍", "战斗结算·释放俘虏",
     "MapEventEnded",
     "仁慈 Mercy ≥ 1　或　有 pm_benevolent",
     "概率 0.4（+0.2 / +0.15）→ EndCaptivityAction.ApplyByReleasedByChoice + 双方关系 +5",
     "每场战斗、逐队掷", "是（领主被放回）", "未搬",
     "与上一条互为反面，同一个仁慈维度驱动"),

    ("A 改队伍", "战斗开场·怯战撤退",
     "MapEventStarted（战斗刚开始，不是结束）",
     "勇气 Valor ≤ −1　或　有 pm_coward；且守方人数 < 攻方 0.7 倍",
     "概率 0.35（+0.2 怯懦特质 / +0.15 人数 <0.4）→ **只打日志和战场播报，不移除队伍**",
     "每场战斗", "仅文字事件", "半可做（只能搬成日志）",
     "更正两处：触发时机是 MapEventStarted（GrudgeBattleBehavior.cs:117），而且 PM 在这里没有任何 API 调用"
     "（:969-973 只有 EventLogger.LogGrudgeEvent / LogBattleDetail）。原版 MapEventSide 只有 Surrender()，"
     "没有「退出战斗」的公开方法，所以「让懦夫真的溜走」做不到；真要做只能拦在加入战斗那一步"),

    ("A 改队伍", "第三方介入（8 种动作）",
     "MapEventStarted（战斗刚开始）",
     "混着判：pm_coward / pm_traitor / pm_vengeful / pm_grateful / pm_chivalrous / pm_heroic / pm_spymaster / pm_schemer / pm_ruthless + 原版 Honor/Mercy/Generosity/Valor 等级 + 好战/冒险向量",
     "半径 45 内最多 6 支队伍各自选一个动作：观望 / 逃跑(懦夫 0.7) / 增援(报恩者) / 复仇 / 倒戈(叛徒 0.6、荣誉≤−1 时 0.25) / 侠义救援(0.6+) / 间谍(0.4) / 趁火打劫(0.35+)，被选中的 SetMoveEngageParty 开进战场",
     "每场战斗 1 次；扫描上限 120 队；侠义救援最多 3 支", "是（第三支军队杀进来）", "已搬（2026-11-26）",
     "PM 最热闹的一处，也是「驰援」这个词真正的出处（不只救友军，还会背刺、趁火打劫）。"
     "我们按半径搜（PM 是遍历全局列表数到 120 就 break），每场最多 6 支；"
     "掷骰改成「战斗 id + 部队 id」派生的确定性伪随机（不扰动 MBRandom 全局流）；"
     "下移动令前先问原版 MapEvent.CanPartyJoinBattle —— PM 不问，所以经常出现部队走过去却站不上队、"
     "被原版 SetMoveModeHold 按停的白跑一趟，我们直接跳过并记日志。"
     "被介入的一方会写一条记忆，进百科近期事件（tp_reinforce / tp_chivalry / tp_revenge / tp_betray / tp_spy / tp_loot）。"),

    ("A 改队伍", "劫掠型领主袭商队",
     "每日 tick，3 天一循环（村庄/商队/赎金三个话题轮着来）",
     "有 pm_raider / pm_ruthless / pm_schemer",
     "半径 5 内、且「双方未交战」的商队 → SetMoveEngageParty，概率 0.12（侠义领主改判 0.04 去护送）",
     "每日；PM 每轮最多扫 30 支商队 × 全部空闲领主部队", "是（领主去打和平商队）", "未搬",
     "更正：突袭概率是 0.12（NonWarPersonalityBehavior.cs:262），0.04 是同一段里侠义护送那支（:252）。"
     "另外它只下移动令，真正开不开战由原版 EncounterManager 决定；我们已搬的「扑杀弱敌」只找交战方，"
     "这条「打非交战目标」的路从没跑过，接之前要实测"),

    ("A 改队伍", "设定战场主动性",
     "MapEventEnded",
     "好战 Aggression / 冒险 RiskTaking",
     "party.Ai.SetInitiative(1 + 好战*0.3 + 冒险*0.2, …, 24 游戏小时)",
     "每场战斗", "间接（更爱找仗）", "已搬",
     "不改目标，改的是「愿不愿意接战」。一行 API：party.Ai.SetInitiative(攻击意向, 避战意向, 24 小时)；"
     "PM 还会顺手改士气（pm_ironwill +8 / pm_veteran +4 / pm_coward −6）"),

    # ---------------- B 层：改世界数值，地图上看不见 ----------------
    ("B 改数值", "统治风格 → 城镇繁荣/忠诚",
     "每日 tick（每城 10% 抽样通过）",
     "四风格打分：仁 / 暴 / 开明 / 尚武，各由 Mercy/Generosity/pm_benevolent/pm_chivalrous/pm_ruthless/pm_miser/pm_strategist/pm_just/pm_conqueror/pm_berserker + 向量阈值累加，最高分须 > 2 才成型",
     "仁：繁荣 +50(若<6000)、忠诚 +1；暴：繁荣 −30(若>1000)、忠诚 −15；开明/尚武类似",
     "每日每城", "城镇面板可见", "未搬", "性格 → 城市状态，是「性格影响世界」最直观的一层"),

    ("B 改数值", "君主风格 → 全国城镇",
     "每日 tick（每国 25% 抽样），且要求 Hero.MainHero 非空",
     "同上（用统治者的向量）",
     "忠诚 +5 / 暴政 −2 / 开明 +3 且繁荣 +20 / 尚武 繁荣 −5",
     "每日每国", "城镇面板可见", "不搬（依赖 MainHero）",
     "整段被 Hero.MainHero != null 门控，专用服务器上没有玩家就完全空转"),

    ("B 改数值", "势力气候 → 城镇氛围",
     "气候画像每 2 天刷新；氛围每日",
     "势力加权平均向量（国王权重 3）+ pm_* 计数，阈值 0.15*总权重 / 维度 > 0.3",
     "繁荣 ±scale*200、忠诚 ±scale*80、治安 ±scale*50（scale = 0.15）",
     "每日", "城镇面板可见", "不搬（统计集合依赖玩家关系）",
     "算气候时用 Hero.MainHero.GetRelation(clan.Leader) >= 20 筛领主，换 null 会改变样本集合"),

    ("B 改数值", "家族宿怨 → 两家关系",
     "每周衰减 + 亲属死亡/被处决/城堡易主/情敌等事件",
     "复仇者 vengeful：门槛 40→30、强度 ×1.25、衰减 ×0.25；宽容 forgiving：强度 ×0.75、衰减 ×2（这两个来自 TraitsOfCalradia，不是 pm_*）",
     "升级时 ChangeRelationAction 扣 1~20 点（= min(20, 积怨/2)）",
     "每周衰减 2 点", "关系面板可见", "未搬",
     "PM 明确排除玩家家族当升级方，玩家只会被动挨扣"),

    ("B 改数值", "NPC 自主通婚",
     "每周 tick",
     "性格相似度进好感增量：0.75 + 相似度*0.25（范围 0.25~1.25）；情愫概率 0.05+(rapport−30)*0.003+相似度*0.04",
     "MarriageAction.Apply(a, b) —— NPC 之间真的结婚、家族合并；私奔还会扣家族关系",
     "每年 2 对成婚、1 对私奔、6 次情愫", "是（家族/旗帜变化）", "部分（CoopFamily 随机版）",
     "PM 这一层是「性格相似度 → 好感 → 撮合」，我们还没有。CoopFamily 有 enableNpcMarriage（默认关）+ npcDailyMarriageChance 的**随机撮合**，不带性格，算覆盖了一半。"),

    ("B 改数值", "新生儿继承特质",
     "出生事件",
     "父母双方 10 维向量取均值 + ±0.1 抖动；再取余弦相似度 ≥0.45 的最多 2 个 pm_* 特质",
     "CustomTraitManager.AddTrait(新生儿, 特质) —— 孩子真的继承父母性格",
     "每次出生", "间接（百科能看到）", "未搬",
     "PM 里少数完全不依赖 MainHero / Mission 的文件，最适合原样搬。但我们的 pm_* 是哈希抽的，继承要想清楚怎么和哈希共存"),

    ("B 改数值", "领主主动送钱给玩家",
     "每日 tick",
     "慷慨 Generosity ≥ 1　或　有 pm_benevolent / pm_heroic / pm_chivalrous / pm_grateful；且关系 ≥ 20、距离 ≤ 55",
     "GiveGoldAction 转账 100~2000（上限对方钱包 15%）+ 关系 +1",
     "全局 3 天一次、每人 14 天一次、每天最多 1 次；基础概率 0.3", "是（金币到账 + 弹窗）", "不搬（依赖 MainHero）", ""),

    ("B 改数值", "家族复仇",
     "玩家处决某领主后触发，之后每小时尝试开对话",
     "无任何性格判定，只有开关 + 亲缘/关系条件",
     "玩家在对话里选「交出凶手」→ 处决实际凶手 + Hero.MainHero 得 10000 金币",
     "每个 (复仇者,凶手,死者) 一次", "是", "不搬（MainHero + 对话）",
     "PM 里唯一直接给玩家一万块的地方"),

    ("B 改数值", "处决/放人后领主表态",
     "玩家处决领主 或 主动放俘",
     "仁慈 ≥ 1 或 pm_benevolent/pm_just → 赞成仁慈；仁慈 ≤ −1 或 pm_ruthless/pm_ambitious/pm_conqueror/pm_raider → 赞成处决",
     "关系 +2 / −2，并写恩/怨记录",
     "每游戏日最多 1 次", "是", "不搬（MainHero.Clan）",
     "注意「附近领主」其实是「玩家全家族」，没有距离判断"),

    ("B 改数值", "玩家五特质成长",
     "处决领主 / 以少胜多 / 主动放俘",
     "无（判的是行为本身）",
     "Hero.MainHero.SetTraitLevel(Honor/Mercy/Valor/Calculating, ±1)，钳到 ±2",
     "每次事件；横幅每天 1 条", "是", "不做（C 组玩家红利）",
     "这是唯一会写回原版五特质的文件，等于「玩家行为反过来塑造自己的性格」"),

    ("B 改数值", "战场增援（NPC 赶来帮玩家）",
     "玩家进入战斗、部署阶段结束时扫描一次",
     "加权 ±0.25：冒险*0.1 好战*0.08 −守成*0.12 忠诚*0.08 +侠义0.15 +公正0.06 −懦夫0.18 −守财奴0.15",
     "半径 50 内筛队伍，把中选队伍的 MapEventSide 改成玩家那侧/对面侧、位置搬到玩家位置，再在战场里 SpawnTroop 刷兵",
     "每场 1 次；刷兵上限 1600 agents", "是（战场）", "不搬（Mission 层）",
     "「驰援」的另一种含义：这里是 NPC 来帮玩家的战斗，纯客户端 Mission 逻辑"),

    # ---------------- C 层：只改算分，不改行为 ----------------
    ("C 只算分", "宿怨/恩情 → 攻城目标分",
     "DefaultTargetScoreCalculatingModel.GetTargetScoreForFaction 每次评估",
     "pm_grateful(关系>0) +0.4、pm_chivalrous +0.25、pm_devoted(同阵营) +0.3；关系<−20 时 pm_vengeful −0.5、pm_traitor −0.4；pm_paranoid −0.15、pm_hesitant −0.2；pm_just 对残暴目标 +0.3",
     "__result *= val，最终收口 0.6 ~ 1.6 倍",
     "每次评分，无节流", "间接（军队改打/改救某处）", "已搬（完整）",
     "2026-11-26 补齐：攻击偏向 GetAttackBias、回防偏向 GetReinforcementBias、围魏 ×1.35、已围攻的目标再 ×1.4，"
     "合成后钳 0.6~1.6（PM 的钳在 1.4 之前）。原版关系与记忆层 Affinity 都参与"),

    ("C 只算分", "背叛概率 → 自动战斗优势",
     "DefaultCombatSimulationModel.GetBattleAdvantage 每次结算",
     "忠诚 Loyalty < 0 → +|忠诚|*0.15；pm_traitor +0.25、pm_ambitious +0.1、pm_paranoid +0.08、pm_coward +0.12、pm_devoted −0.4、pm_loyalguard −0.25；忠诚 > 0.5 → −忠诚*0.2",
     "背叛率 × 0.3 × 权重，从该方自动战斗优势里扣掉",
     "每次自动结算", "间接（自动战斗胜负）", "已搬",
     "名字叫「背叛」，但它不会真的让部队倒戈，只是让该方算得弱一点（优势 −背叛率×0.3×权重，背叛率钳 0~0.7）。最容易误读的一个文件"),

    ("C 只算分", "计谋偏置 → 围城/宣战/战斗",
     "3 个 patch 各自调用",
     "pm_strategist / pm_tactician / pm_spymaster / pm_schemer / pm_diplomat / pm_paranoid / pm_devoted / pm_defender / pm_hesitant",
     "围城目标 ×1.35（围魏）、宣战分 ×(1+0.3+0.35+0.2)（借刀）、守方优势 +0.5×空城计（空城计）",
     "每次", "间接", "已搬（三条活的）",
     "围魏 GetWeiZhaoBias 接在目标分、借刀 GetBorrowSwordBias 接在宣战分、空城计 GetEmptyCityBluff 接在守方战斗优势。"
     "GetFeintBias 和 GetFomentDiscordEffect 全代码里没有调用点，是死代码，没接"),

    ("C 只算分", "厌战 → 宣战/议和分",
     "9 个事件（战斗结束/村庄被掠/领主被杀/被俘/城易主/商队被毁/围城起止）+ 每日",
     "统治者系数 = 1 − 好战*0.3 + 仁慈*0.3 + 外交*0.1 − 经济*0.05，钳 0.5~1.6",
     "宣战分 ×(1 − 厌战/100*0.5)、议和分 ×(1 + 厌战/100*0.8)",
     "每日每对交战 +2.5；战斗 +1.5~22", "间接（更容易议和）", "已搬（核心）",
     "2026-11-26 接了状态 + 9 个事件源 + 宣战/议和两处乘数；按「受影响的国 → 对手」分桶，"
     "统治者系数 1−好战*0.3+仁慈*0.3+外交*0.1−经济*0.05 钳 0.5~1.6。里程碑播报（IsCritical / 通知）属表现层，没接"),

    ("C 只算分", "停战 / 互不侵犯协定",
     "事件 + 每日 tick（每周最多促成 1 对）",
     "双方统治者外交均值*0.14 + 好感*0.12，且两人关系 ≥ 45",
     "SignNonAggressionPact（90 天）+ 关系 +2；撕约 −18",
     "停战 30 天、NAP 90 天", "间接", "未搬（不是搬公式，是新建条约系统）",
     "NAP 是 PM 自己建的内部状态，原版外交界面看不到。要做等于新写一套「条约状态 + 每周撮合 + 撕约惩罚」，"
     "而且这份状态要不要跨端同步没有现成答案 —— 建议单独排期，不塞进「搬公式」这一批"),

    # ---------------- D 层：玩家内容 / UI，不需要搬或搬不了 ----------------
    ("D 玩家/UI", "战场播报",
     "开战时",
     "双方统帅性格特质 + 士兵特质统计",
     "屏幕喊【进攻方统帅】X 特质：莽夫、冷酷 / 【进攻方士兵】共 N 人，其中 M 人拥有性格特质 + 号角 + 士气波",
     "每场战斗", "战场", "不搬（Mission 层）",
     "PM 最有存在感的表现层，但整个是 MissionBehavior，我们的边界是不进 Mission"),

    ("D 玩家/UI", "事件面板 / 人格日报",
     "人格觉醒、政策播报、世界事件",
     "—",
     "自建 prefab 事件面板 + 通知",
     "事件驱动", "UI", "已有百科分区替代",
     "我们在大地图层用「近期事件」分区做等价物"),

    ("D 玩家/UI", "百科雷达 / 事迹 / 影响力",
     "百科角色页",
     "—",
     "PMEncyclopediaMixin（性格雷达）+ DeedsExtension / InfluenceExtension，走 UIExtenderEx 的 PrefabExtension",
     "客户端", "UI", "已有（形式不同）",
     "PM 的百科里没有「特质」这一行，它放的是雷达图。我们放的是特质文字列表 + 决策倾向，更直接"),
]


wb = Workbook()

# ================= Sheet1: 输入源 =================
ws = wb.active
ws.title = "输入源"
headers = ["分类", "来源", "触发条件"] + DIMS + ["状态", "说明"]
ws.append(headers)
for c in range(1, len(headers) + 1):
    cell = ws.cell(row=1, column=c)
    cell.fill = HEAD_FILL
    cell.font = HEAD_FONT
    cell.alignment = Alignment(horizontal="center", vertical="center", wrap_text=True)
ws.freeze_panes = "D2"

widths = [16, 30, 46] + [6] * len(DIMS) + [16, 52]
for i, w in enumerate(widths, start=1):
    ws.column_dimensions[get_column_letter(i)].width = w

for r in rows:
    ws.append([r["分类"], r["来源"], r["触发条件"]] + [r[d] for d in DIMS] + [r["状态"], r["说明"]])
    row_idx = ws.max_row
    for c in range(1, len(headers) + 1):
        cell = ws.cell(row=row_idx, column=c)
        cell.border = BORDER
        cell.alignment = Alignment(vertical="top", wrap_text=(c <= 3 or c >= len(headers)))
        cell.font = Font(size=9)
    status = r["状态"]
    fill = DONE_FILL if status.startswith("已实现") else (TODO_FILL if "未实现" in status else GROUP_FILL)
    ws.cell(row=row_idx, column=3 + len(DIMS) + 1).fill = fill
    ws.cell(row=row_idx, column=3 + len(DIMS) + 1).font = Font(size=9)
    for c in range(4, 4 + len(DIMS)):
        v = ws.cell(row=row_idx, column=c).value
        ws.cell(row=row_idx, column=c).number_format = "0.00"
        ws.cell(row=row_idx, column=c).font = Font(size=9)
        if v:
            ws.cell(row=row_idx, column=c).fill = PatternFill("solid", fgColor="FCE4D6" if v < 0 else "E8F4EA")
    fit_height(ws, row_idx,
               [r["分类"], r["来源"], r["触发条件"], r["状态"], r["说明"]],
               [widths[0], widths[1], widths[2], widths[-2], widths[-1]])

# ================= Sheet2: 行为触发 =================
ws2 = wb.create_sheet("行为触发")
b_headers = ["层", "行为", "触发时机", "性格条件（PM 原文阈值）",
             "PM 执行的动作", "频率 / 上限", "大地图可见", "我们状态", "说明"]
ws2.append(b_headers)
for c in range(1, len(b_headers) + 1):
    cell = ws2.cell(row=1, column=c)
    cell.fill = HEAD_FILL
    cell.font = HEAD_FONT
    cell.alignment = Alignment(horizontal="center", vertical="center", wrap_text=True)
ws2.freeze_panes = "C2"

LAYER_FILL = {"A": LAYER_A, "B": LAYER_B, "C": LAYER_C, "D": LAYER_D}
STATUS_FILL = {"已搬": DONE_FILL, "未搬": TODO_FILL}
b_widths = [11, 26, 34, 46, 56, 26, 16, 22, 46]
for i, w in enumerate(b_widths, start=1):
    ws2.column_dimensions[get_column_letter(i)].width = w

for row in BEHAVIORS:
    ws2.append(list(row))
    idx = ws2.max_row
    for c in range(1, len(b_headers) + 1):
        cell = ws2.cell(row=idx, column=c)
        cell.border = BORDER
        cell.alignment = Alignment(vertical="top", wrap_text=True)
        cell.font = Font(size=9)
    ws2.cell(row=idx, column=1).fill = LAYER_FILL[row[0][0]]
    ws2.cell(row=idx, column=1).font = Font(size=9, bold=True)
    st = row[7]
    ws2.cell(row=idx, column=8).fill = STATUS_FILL.get(st, SKIP_FILL)
    ws2.cell(row=idx, column=8).font = Font(size=9, bold=True)
    fit_height(ws2, idx, list(row), b_widths)

# ================= Sheet3: 汇总 =================
ws3 = wb.create_sheet("汇总")
S3W = [30, 40, 44, 50]
S3_TOTAL = sum(S3W) - 3
for i, w in enumerate(S3W, start=1):
    ws3.column_dimensions[get_column_letter(i)].width = w


def s3_grid(values, bold=False, fill=None):
    ws3.append(list(values))
    r = ws3.max_row
    for c in range(1, len(values) + 1):
        cell = ws3.cell(row=r, column=c)
        cell.border = BORDER
        cell.alignment = Alignment(vertical="top", wrap_text=True)
        cell.font = Font(size=9, bold=bold)
        if fill:
            cell.fill = fill
    fit_height(ws3, r, list(values), S3W)
    return r


def s3_head(values):
    ws3.append(list(values))
    r = ws3.max_row
    for c in range(1, len(values) + 1):
        cell = ws3.cell(row=r, column=c)
        cell.fill = HEAD_FILL
        cell.font = HEAD_FONT
        cell.alignment = Alignment(horizontal="center", vertical="center", wrap_text=True)
    ws3.row_dimensions[r].height = 20
    return r


def s3_title(text):
    ws3.append([text])
    r = ws3.max_row
    ws3.merge_cells(start_row=r, start_column=1, end_row=r, end_column=4)
    cell = ws3.cell(row=r, column=1)
    cell.font = Font(bold=True, size=11)
    cell.alignment = Alignment(vertical="center")
    ws3.row_dimensions[r].height = 22
    return r


def s3_note(text):
    ws3.append([text])
    r = ws3.max_row
    ws3.merge_cells(start_row=r, start_column=1, end_row=r, end_column=4)
    cell = ws3.cell(row=r, column=1)
    cell.alignment = Alignment(wrap_text=True, vertical="top")
    cell.font = Font(size=10)
    fit_height(ws3, r, [text], [S3_TOTAL], base=13.5, pad=4)
    return r


def s3_blank():
    ws3.append([None])


s3_head(["类别", "条数", "状态", "说明"])
summary = [
    ("1 原版特质模板", 10, "已实现", "5 个特质 × 正/负模板，等级 × 0.5"),
    ("2 技能特质", 10, "已实现", "只判有无，每块 +0.05~0.15"),
    ("3 性格倾向 Persona", 4, "已实现", "只判有无"),
    ("4 政体", 3, "已实现", "只判有无"),
    ("5 自定义特质 pm_*", 28, "已实现（确定性抽取）", "单维 ±0.3~0.45；一人 2~4 个（哈希抽，双端一致）"),
    ("6 抖动", 1, "我方特有", "±1 确定性抖动，注入 5 个维度"),
]
for s in summary:
    s3_grid(s)

s3_blank()
s3_grid(["对比项", "PM", "我们（本次改动前）", "我们（本次改动后）"], bold=True, fill=GROUP_FILL)
for c in [
    ("输入源条数", "17 块固定 + 28 个 pm_*", "5 个特质", "17 块固定 + 28 个 pm_*"),
    ("单维实测上限（仅特质层）", "约 ±0.8~1.0", "±0.30（+抖动 ≈ 0.38）", "中位 0.40 / p90 0.60 / 最大 0.85"),
    ("驱动阈值 0.45 能否达到", "能", "不能（冒烟实测命中 0）", "能（冒烟实测 613 次驱动）"),
    ("目标评分乘数实测", "p90 约 1.4", "p90 约 1.17", "中位 1.046 / p90 1.332 / 最大 1.556"),
]:
    s3_grid(c)

# ---- 两层结构 ----
s3_blank()
s3_title("性格在 PM 里分两层")
s3_grid(["层", "作用", "表现在哪", "我们状态"], bold=True, fill=GROUP_FILL)
for row in [
    ("第一层 算分层", "把性格算成 10 维向量，再当乘数乘到目标分 / 宣战分 / 战斗优势上",
     "AI 的选择偏好变了，但行为类型不变（见「输入源」表）", "已搬大部分"),
    ("第二层 触发层", "某个维度或特质过阈值，就直接指定一个行为，越过原版自己的选择逻辑",
     "队伍真的改道、加入战斗、处决俘虏（见「行为触发」表）", "只搬了 4 种冲动里的 2 种"),
]:
    s3_grid(row)

# ---- 修正与结论 ----
s3_blank()
s3_title("关于「56 个 tick 行为」这个说法 —— 修正")
for t in [
    "我之前说过 PM 有「50 个乘数补丁 + 3 处改 AI 意图 + 56 个 tick 行为」，其中 56 这个数字不准确。",
    "56 是 PM 的 CampaignBehavior 总数（57 个，去掉基类），不是「会触发行为的东西」的个数。逐个文件看过之后，这 57 个的真实分布是：",
    "· 真正会改变大地图队伍走向的：只有 4 个文件（驱动系统、第三方介入、商队袭击、玩家下令的剿匪 / 巡逻）。前两个才是「性格触发行为」。",
    "· 只改世界数值（繁荣 / 忠诚 / 治安 / 关系 / 婚姻 / 金钱）：约 12 个文件。地图上看不见，但面板里能查到。",
    "· 只改算分（目标分 / 宣战分 / 战斗优势 / 厌战）：8 个文件，都是 Harmony 乘数，不改行为类型。",
    "· 纯玩家体验（送礼 / 复仇给钱 / 锦标赛 / 间谍 / 雇佣兵声望 / 玩家特质成长 / 事件面板）：约 15 个文件，全部以 Hero.MainHero 为存在前提。",
    "· 纯记录 / 账本 / 记忆 / 日志 / UI：约 18 个文件，不改变任何世界状态。",
    "结论：PM 那套「成熟」主要体现在第一层（乘数覆盖面广、数值调得细）；第二层其实只有 2~3 个入口做得比较深。这对我们是好消息——触发层要补的东西不多。",
]:
    s3_note(t)

s3_blank()
s3_title("我们与 PM 在触发层的差距")
for t in [
    "1. 四种冲动**全部搬完**（2026-11-26）：驰援友军 / 追击宿敌 / 扑杀弱敌 / 回防老家，顺序也对齐 PM。",
    "2. 战斗结算那一整套已搬一部分：第三方介入（8 种动作）2026-11-26 完成；还缺处决 / 释放 / 怯逃。",
    "3. 缺商队袭击（劫掠型领主主动打和平商队）。",
    "4. 缺「性格 → 城镇繁荣 / 忠诚」这一整层（统治风格 / 君主风格 / 势力气候）。",
    "5. 缺 PM 的整套**对话层**（军事建议 / 战俘谈判 / 间谍 / 外交 / 亲属求情 / 荣誉债 等 13 组）——"
    "这是玩家 ↔ NPC 的客户端交互，效果要服务端权威执行，我们还没有那条效果通道。详见「PM 的对话」页。",
    "6. 我们多做的：复仇誓言、恩怨对话兜底、近期事件并入原版事件列表、性格 → 工资 / 带兵上限 / 军团影响力、"
    "确定性哈希特质、厌战系统、第三方介入的在飞订单（应验 / 补令 / 夭折）。",
]:
    s3_note(t)

s3_blank()
s3_title("备注")
for t in [
    "1. 所有数值均照抄 PersonalityMatters v1.0.0.3（反编译）的 TraitVectorSystem，未改一位小数。",
    "2. 「触发条件」里的等级加权：只有前 10 行（原版特质）乘 等级×0.5；其余全部是「有没有」判断。",
    "3. pm_* 实现方式与 PM 不同：PM 随机抽完存进自己的存档（还能被事件增删）；我们用 StringId 的 FNV-1a 哈希确定性抽取，同一英雄永远同一组，双端一致、不占存档、不用网络同步。",
    "4. 抖动是 PM 没有的，属于我们的补充，不影响与 PM 的数值对照。",
    "5. 「行为触发」表里标「未搬」的，绝大多数不是搬不动，而是还没排期；标「不搬」的是真的搬不了（Mission 层 / 强依赖 Hero.MainHero / 玩家对话）。",
]:
    s3_note(t)

# ================= Sheet4: 我们做了什么 =================
# 这张表是「现状清单」：列的是**我们自己的功能**，不是 PM 的。
# 每行都能在 LivingCharacters.log 或游戏界面里找到对应证据。
FEATURES = [
    ("A 内核", "10 维性格向量（原版 5 特质 ± + 10 个技能特质 + 28 个 pm_* 特质）",
     "—", "百科「人格倾向」", "已做",
     "输入源 57 行全部真的读到；pm_* 用 StringId 的 FNV-1a 哈希确定性抽取，同一英雄永远同一组，双端一致"),
    ("A 内核", "组合人格（6 种，如「铁血屠夫」「仁厚长者」）",
     "—", "百科「性情」", "已做", "和 PM 的 15 种组合表不同，我们的 6 种是另一套"),
    ("A 内核", "决策倾向文字（对战争 +28%、议和 +6%…）",
     "show_numbers", "百科「决策倾向」", "已做", "数字由 PersonalityModifiers 现算，和 AI 实际用的系数同一份代码"),

    ("B 算分", "宣战 / 议和评分", "ai_war / ai_peace", "日志 [ai] 宣战 x1.08", "已做",
     "后置 ×系数，PM 公式原样"),
    ("B 算分", "投靠王国评分", "ai_join", "日志 [ai] 投靠", "已做", "含关系 + 好感两项"),
    ("B 算分", "人际好感增速", "ai_relation", "日志 [ai] 好感", "已做", "双方性格相似度也算进去"),
    ("B 算分", "行军目标分（好感 × 性格 × 恩怨 × 围魏，钳 0.6~1.6）",
     "ai_enable", "日志「目标 A -> B aff= pers= grudge= weiZhao= mod=」", "已做",
     "围攻目标再 ×1.4；这是记忆层唯一驱动 AI 的地方"),
    ("B 算分", "巡逻（攻势 / 守势）", "恒开", "日志 [ai] 攻势/守势巡逻", "已做", ""),
    ("B 算分", "结盟 / 盟友叫战 / 贸易协定（+分不是乘数）",
     "ai_alliance / ai_trade", "日志 [ai] 结盟 +25", "已做", "±25 / ±18 / ±20"),
    ("B 算分", "王国投票（所有 KingdomDecision 子类）", "ai_vote", "日志 [ai] 投票", "已做", "反射挂全部子类"),
    ("B 算分", "自动战斗优势（+ 背叛率 − + 空城计 +）", "ai_battle", "日志 [ai] 战斗优势(攻/守)", "已做",
     "明细写进「指挥官性格加成」"),
    ("B 算分", "AI 领主每日补兵", "ai_troop_growth", "日志 [ai] 补兵", "已做", "直接加兵种经验"),
    ("B 算分", "工资 / 带兵上限 / 军团影响力成本（**双端都要挂**）",
     "ai_wage / ai_size_limit / ai_influence_cost", "游戏界面本身的数字", "已做",
     "双端不一致会导致界面显示与实际扣除不符"),
    ("B 算分", "拉军团否决（越线：性格极端直接 false）", "ai_army_ban（默认关）",
     "日志 [ai] 军团否决", "已做", "风险最高的一处，默认不开"),
    ("B 算分", "厌战（9 个事件源累积 0~100 → 宣战 / 议和）",
     "ai_war_exhaustion + ai_war_exhaustion_scale", "日志 [exh]", "已做",
     "scale 默认 0.5（实测 1.0 时 26 天吃满，0.5 约 52 天）"),

    ("C 触发", "战场主动性 + 士气（战后给双方统领 SetInitiative）", "ai_battle_stance",
     "日志 [ai] 主动性 攻击= 避战=", "已做", "24 游戏小时后原版自动恢复"),
    ("C 触发", "驰援友军（改 AI 已选行为）", "ai_drive + ai_drive_reinforce",
     "日志 [ai] 驱动 … → 驰援 …", "已做", "半径 60，忠诚 ≥0.5 或 pm_chivalrous"),
    ("C 触发", "追击宿敌（原版没有的行为）", "ai_drive + ai_drive_revenge",
     "日志 → 追击宿敌", "已做", "判据是我们自己的记忆层 GetHarm"),
    ("C 触发", "扑杀弱敌", "ai_drive", "日志 → 扑向 …", "已做", "半径 80（PM 是 45）"),
    ("C 触发", "回防老家", "ai_drive", "日志 → 回防 …", "已做", "「离家 >30」是触发、「老家被围」是排除"),
    ("C 触发", "第三方介入 8 档（观望 / 绕道 / 增援 / 侠义 / 复仇 / 倒戈 / 间谍 / 打劫）",
     "ai_third_party + ai_third_party_radius + ai_third_party_max",
     "日志 [tp] 战斗 … 扫描= 候选= 介入=", "已做（2026-11-26）",
     "PM GrudgeBattleBehavior 完整移植；掷骰改确定性、下移令前先问 CanPartyJoinBattle"),
    ("C 触发", "第三方介入的「在飞订单」：应验 / 补令 / 夭折 / 第二波",
     "ai_third_party_waves（默认 1，设 0 = 只扫一次）",
     "日志 [tp] 应验 / 补令 / 夭折 / 战斗结束时还有 N 支在赶路", "已做（2026-11-27）",
     "Coop 里战斗期间时间照走，下令到到场隔几个游戏小时，这段必须盯着"),

    ("D 记忆", "成对记忆 8 类（battle / raid / kin_executed / released / fief / marriage / revenge_oath / tp_*）",
     "memory_enable", "百科「近期事件」+ 存档", "已做", "衰减半衰期 45 天，随存档走"),
    ("D 记忆", "复仇誓言「X 发誓要报复 Y」（带百科链接，每对一次）", "revenge_oath",
     "原版右侧事件列表", "已做（我们补的，原版那几条是写死的前史）", "积怨 ≥0.35 触发"),
    ("D 记忆", "恩怨对话兜底（原版只会说 I'm not sure why）", "—", "领主对话", "已做（我们补的）",
     "只在原版给不出理由时补一句"),
    ("D 显示", "近期事件并入原版右侧事件列表（不自建折叠框）", "encyclopedia_events", "百科右侧", "已做",
     "只补原版没有的：掠村 / 亲属被处决 / 复仇誓言 / 第三方介入；战斗/婚姻/释放/易主原版已有，不再重复"),
    ("D 显示", "自建可折叠分区（早期方案）", "encyclopedia_events_section", "百科", "已删除（2026-11-28）",
     "和上面那条显示同一批数据，纯重复；配置项与代码一并删除"),
    ("D 显示", "记忆 → AI（好感影响目标分）", "ai_weight", "目标分日志 aff=", "已做", "设 0 即断开记忆与 AI"),
    ("E 保护", "读档期 GameTexts 兜底（修百科崩溃）", "guard_game_texts", "不再崩，日志 [guard]", "已做", ""),
    ("E 保护", "全表性格指纹 digest（双端一致性核对）", "—", "启动日志 [perf] digest=0x…", "已做",
     "2210 英雄，× 个英雄全表重算 ms 级"),
]

# ================= Sheet5: PM 的对话 =================
# PM 的对话层是「玩家 ↔ NPC」的客户端交互，效果必须服务端权威执行。
# 我们目前一条都没搬 —— 不是搬不动，是缺「客户端点选 → 服务端执行」的效果通道。
DIALOGS = [
    ("军事建议", "军务建议菜单（pm_advice_menu / pm_advice_options）×64 个对话点",
     "领主对话主菜单，满足关系/身份条件时", "PM 的做法：进攻 / 防守 / 增援 / 追击 + 选具体城镇（分页）+ 猎杀附近敌人 + 送礼。"
     "还会先报「这位领主性格：残暴好战 / 仁慈宽厚 / 稳重守成…」，再按性格把他的反应标成「建议」或「[受阻]」；"
     "关系不够时说「你与这位领主还不够熟络，他不想听你指手画脚。」",
     "未搬", "这是 PM 对话里最大的一块（一个文件 2473 行）。效果 = 给 AI 领主下移动令，"
     "我们已经有 SetMoveEngageParty / SetMoveGoToSettlement 的能力，缺的是「客户端点选 → 服务端执行」的通道"),
    ("军事建议", "战前建议（pm_badv_*）", "战前菜单", "进攻 / 防守 / 追击三选一，领主按性格接受或拒绝",
     "未搬", "同上"),
    ("巡逻", "巡逻队战术指令（pm_patrol_*）", "和巡逻队对话",
     "「我有一些战术指令给你。」→ 前往最近的友方城池增援驻守 / 清剿附近城池周边匪徒 / 搜遍全区域扫荡匪徒，"
     "带确认流程（「就这么办！」「我再想想。」）", "未搬", "效果是改巡逻队的移动目标，同上有通道就能做"),
    ("仪式", "pm_ritual_*", "满足条件时", "「{PM_RITUAL_DESC}」→ 做 / 不做 → 结果文本", "未搬",
     "反编译里没有注释，语义要读 IL 才能确定；优先级低"),
    ("送礼", "pm_gift_*", "领主对话主菜单",
     "三档金额（一份薄礼 / 一袋银币 / 一箱金币，按第纳尔）换关系，钱不够时选项不可点", "未搬",
     "效果 = 服务端扣钱 + 加关系"),
    ("战俘谈判", "pm_bt_*（BattleTalkBehavior，14 个对话点）", "战俘 / 战场",
     "「说说看，我手里的消息值多少钱？」「我凭什么相信你的情报？」「给我一个不杀你的理由。」"
     "「赎金的事好说，我不为难你。」—— 情报换钱、求活命、忠诚表态、赎金；玩家回应（同意 / 嘲弄 / 离开）影响结局",
     "未搬", "这是 PM 里唯一「战斗场景里对话」的模块；效果 = 释放 / 处决 / 给钱，正好和我们要做的处决释放那批一起"),
    ("婚姻", "提亲 / 求婚 / 打听（MarriageDialogBehavior）", "领主对话主菜单",
     "「（提亲）我想与你结为连理。」「（求婚）愿与你结为连理。」"
     "「（打听）依你看，谁与我性情相投？」→ 按性格相似度列出候选：「依你的性情，眼下较为相投的有：…」"
     "没人时「眼下并无与你门当户对、又性情相投之人。」", "部分（CoopFamily 有快捷求婚）",
     "CoopFamily 已经有「直接求婚 / 提亲」对话；**缺的是「按性格相投推荐对象」这一条**——"
     "它正好需要我们的 10 维向量，是个很划算的小功能"),
    ("同伴", "交心 / 勉励 / 挽留 / 放行（CompanionDialogBehavior）", "同伴对话",
     "「（交心）你近来可还愿意追随我？」同伴按性格决定去留；玩家可挽留（「我们一路走来，何必言去？」）",
     "未搬", "效果 = 改家族归属，要权威通道"),
    ("间谍", "密谈（EspionageDialogBehavior）", "领主对话",
     "「（密谈）替我办件暗中的事。」→ 打探敌情（花钱买消息）/ 离间敌国（挑动重臣反目）/ 策反敌将（离间其与君主）",
     "未搬", "要「情报」状态 + 花钱 + 关系效果三样"),
    ("外交", "查看外交状态 + 提议互不侵犯（DiplomacyDialogBehavior）", "领主对话",
     "输出「交战中」「互不侵犯协议有效」；「提议签订九十日互不侵犯协议」", "未搬",
     "**NAP 不是原版概念**，要自建条约状态机（这就是「行为触发」表里标「大」的那条）"),
    ("名声", "打听旁人如何说我（FameDialogBehavior）", "领主对话",
     "「（打听）旁人如何说我？」→ NPC 按你的名声 / 性格回答", "未搬",
     "纯文本，最容易搬；但需要服务端把「名声」数据给客户端"),
    ("亲属求情", "亲属被俘求情 + 说服（FamilyAppealBehavior + FamilyAppealPersuasion）",
     "自动弹出 / 玩家主动问", "「我想求你一件事：X 是我的亲人，请你放过这位俘虏。」"
     "→ 答应放人 / 拒绝；玩家还可以「请听我解释，或许我能说服你」走 persuasion 玩法",
     "未搬", "依赖「释放俘虏」动作（我们还没做处决 / 释放那批）"),
    ("家族复仇", "亲属遇害要凶手（FamilyRevengeBehavior）", "自动弹出 / 玩家主动问",
     "「X 处决了我的亲人 Y。如果能把凶手带来…」→ 玩家交出凶手 → 处决真凶", "未搬",
     "同样依赖处决动作"),
    ("荣誉债", "还记得我释放过你们的人吗（HonorDebtBehavior）", "领主对话",
     "「还记得我曾释放过你们的人吗？」→「我记得你放走了 X。这份恩情，我不会忘记。」→ 报恩", "未搬",
     "我们的记忆层已经有 released 记录，数据是现成的"),
    ("传闻", "把私情 / 婚约传闻告诉对方（SocialBondBehavior）", "领主对话",
     "「我听说 X 与 Y 曾有私情…」→ 影响那一桩婚事（退婚 / 私奔）", "未搬",
     "要和 CoopFamily 的婚姻系统耦合"),
    ("锦标赛/配偶", "献上锦标赛胜利 / 夸配偶 / 送配偶礼物（LegacyTournamentSystem）", "配偶对话",
     "「我想把最近一场锦标赛的胜利献给你。」「亲爱的，你今日容光焕发。」→ 加关系", "未搬",
     "纯关系增益，价值一般"),
]


def make_table_sheet(title, headers, widths, data, status_col, status_fills, freeze):
    sheet = wb.create_sheet(title)
    sheet.append(headers)
    for c in range(1, len(headers) + 1):
        cell = sheet.cell(row=1, column=c)
        cell.fill = HEAD_FILL
        cell.font = HEAD_FONT
        cell.alignment = Alignment(horizontal="center", vertical="center", wrap_text=True)
    sheet.freeze_panes = freeze
    for i, w in enumerate(widths, start=1):
        sheet.column_dimensions[get_column_letter(i)].width = w
    for row in data:
        sheet.append(list(row))
        idx = sheet.max_row
        for c in range(1, len(headers) + 1):
            cell = sheet.cell(row=idx, column=c)
            cell.border = BORDER
            cell.alignment = Alignment(vertical="top", wrap_text=True)
            cell.font = Font(size=9)
        sheet.cell(row=idx, column=1).font = Font(size=9, bold=True)
        st = row[status_col - 1]
        sheet.cell(row=idx, column=status_col).fill = status_fills(st)
        sheet.cell(row=idx, column=status_col).font = Font(size=9, bold=True)
        fit_height(sheet, idx, list(row), widths)
    return sheet


ws4 = make_table_sheet(
    "我们做了什么",
    ["分类", "功能", "开关 / 配置", "在哪能看到", "现状", "说明"],
    [11, 44, 34, 34, 24, 56],
    FEATURES,
    5,
    lambda st: DONE_FILL if st.startswith("已做") or st.startswith("部分") else TODO_FILL,
    "C2",
)

ws5 = make_table_sheet(
    "PM 的对话",
    ["组", "对话 / 节点", "什么时候出现", "PM 的做法（原文）", "我们状态", "说明"],
    [12, 40, 26, 62, 16, 50],
    DIALOGS,
    5,
    lambda st: DONE_FILL if st.startswith("已") else (TODO_FILL if st.startswith("未") else SKIP_FILL),
    "C2",
)

here = os.path.dirname(os.path.abspath(__file__))
out = os.path.join(os.path.dirname(here), "docs", "性格输入源-对照表.xlsx")# 可选：第二个参数指定输出路径（Excel 开着原文件时写到旁边，避免 PermissionError）
if len(sys.argv) > 1:
    out = sys.argv[1]
os.makedirs(os.path.dirname(out), exist_ok=True)
wb.save(out)
print("saved:", out)
print("输入源 rows:", ws.max_row - 1)
print("行为触发 rows:", ws2.max_row - 1)
