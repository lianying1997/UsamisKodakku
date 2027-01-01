using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using KodakkuAssist.Data;
using KodakkuAssist.Extensions;
using KodakkuAssist.Module.GameEvent;
using KodakkuAssist.Module.GameEvent.Struct;
using KodakkuAssist.Module.GameEvent.Types;
using KodakkuAssist.Module.GameOperate;
using KodakkuAssist.Script;

namespace UsamisKodakku.Scripts._06_EndWalker.TopReborn;

public partial class TopReborn
{
    [UserSetting("启用指挥模式（自动为小队成员标点）")]
    public bool CommanderMode { get; set; } = false;

    [UserSetting("指挥模式：仅本地标点（测试用，不发送至小队）")]
    public bool CommanderLocalMark { get; set; } = false;

    // 指挥模式专用优先级字典（与指路侧 _pd 隔离，各阶段按固定格式拼位并用 ShowPriorities 输出）
    private readonly PriorityDict _pdCommander = new();

    #region 指挥模式辅助方法

    // 职能索引：0=MT, 1=ST, 2=H1, 3=H2, 4=D1, 5=D2, 6=D3, 7=D4
    // 与 P1A/P1B/P2A/P3B 一致：H1(1) < MT(2) < ST(3) < D1(4) < D2(5) < D3(6) < D4(7) < H2(8)
    private static readonly List<int> HtdhBasePriorities = [2, 3, 1, 8, 4, 5, 6, 7];
    // 与 P2C/P5 一致：MT < ST < H1 < H2 < D1 < D2 < D3 < D4
    private static readonly List<int> ThdBasePriorities = [0, 1, 2, 3, 4, 5, 6, 7];
    // 与 P4 一致：左半 MT(1)<D3(2)<H1(3)<D1(4)，右半 D2(5)<H2(6)<D4(7)<ST(8)
    private static readonly List<int> P4BasePriorities = [1, 8, 3, 6, 4, 5, 2, 7];

    private static readonly MarkType[] StandardEightMarks =
    [
        MarkType.Attack1, MarkType.Attack2, MarkType.Attack3, MarkType.Attack4,
        MarkType.Bind1, MarkType.Bind2, MarkType.Stop1, MarkType.Stop2
    ];

    private void ResetCommanderState()
    {
        lock (_pdCommander)
        {
            _pdCommander.Init("指挥初始化");
            _commanderP2AIsRemote = false;
            _commanderP2ASonyReady = false;
            _commanderP2AEyeLaserDone = false;
            _commanderP2AStackHandled = false;
        }
    }

    private void CommanderMarkByIdx(ScriptAccessory sa, int idx, MarkType marker)
    {
        if (!CommanderMode) return;
        if (idx < 0 || idx >= sa.Data.PartyList.Count) return;
        sa.MarkPlayerByIdx(idx, marker, enable: true, local: CommanderLocalMark);
    }

    private void CommanderMarkClear(ScriptAccessory sa)
    {
        if (!CommanderMode) return;
        sa.MarkClear(enable: true, local: CommanderLocalMark);
    }

    private void CommanderMarkByRankList(ScriptAccessory sa, int[] rankedKeys, MarkType[] marks)
    {
        CommanderMarkClear(sa);
        for (int i = 0; i < marks.Length && i < rankedKeys.Length; i++)
            CommanderMarkByIdx(sa, rankedKeys[i], marks[i]);
    }

    private int[] SnapshotCommanderRankedKeys()
    {
        int count = _pdCommander.Entries.Count;
        int[] keys = new int[count];
        for (int r = 0; r < count; r++)
            keys[r] = _pdCommander.GetEntryAtRank(r).Key;
        return keys;
    }

    private static IBattleChara? GetPartyBattleChara(ScriptAccessory sa, int idx)
    {
        if (idx < 0 || idx >= sa.Data.PartyList.Count) return null;
        return sa.GetById(sa.Data.PartyList[idx]) as IBattleChara;
    }

    private bool FillP1BuffPriorities(ScriptAccessory sa, string title)
    {
        // 十位：1~4 号麻将（3004/3005/3006/3451 -> +10/+20/+30/+40）；个位：HTDH 基础优先值（1~8）
        _pdCommander.Init(title);
        _pdCommander.AddPriorities(HtdhBasePriorities);

        for (int i = 0; i < sa.Data.PartyList.Count; i++)
        {
            var chara = GetPartyBattleChara(sa, i);
            if (chara == null) continue;

            int addVal = 0;
            if (chara.HasStatus(3004)) addVal = 10;
            else if (chara.HasStatus(3005)) addVal = 20;
            else if (chara.HasStatus(3006)) addVal = 30;
            else if (chara.HasStatus(3451)) addVal = 40;

            if (addVal > 0)
                _pdCommander.AddPriority(i, addVal);
        }

        int[] counts = new int[4];
        foreach (var entry in _pdCommander.Entries.Values)
        {
            int tens = entry.Value.GetDecimalDigit(1);
            if (tens is < 1 or > 4)
            {
                sa.DebugMsg($"[指挥] {title} 麻将Buff未收齐");
                return false;
            }
            counts[tens - 1]++;
        }

        if (counts.Any(c => c != 2))
        {
            sa.DebugMsg($"[指挥] {title} 麻将人数异常：{string.Join(",", counts)}");
            return false;
        }

        return true;
    }

    #endregion

    #region P1A 线塔指挥

    private void MarkP1ARound(ScriptAccessory sa, int round)
    {
        // round 1..4: 踩塔为第 round 组，接线为第 (round + 1) % 4 + 1 组（R1:1塔3线, R2:2塔4线, R3:3塔1线, R4:4塔2线）
        int towerGroup = round - 1;
        int tetherGroup = (round + 1) % 4;

        int[] rankedKeys;
        string debugText;
        lock (_pdCommander)
        {
            rankedKeys = SnapshotCommanderRankedKeys();
            debugText = _pdCommander.ShowPriorities();
        }

        sa.DebugMsg(debugText);
        CommanderMarkClear(sa);
        CommanderMarkByIdx(sa, rankedKeys[towerGroup * 2], MarkType.Attack1);
        CommanderMarkByIdx(sa, rankedKeys[towerGroup * 2 + 1], MarkType.Attack2);
        CommanderMarkByIdx(sa, rankedKeys[tetherGroup * 2], MarkType.Stop1);
        CommanderMarkByIdx(sa, rankedKeys[tetherGroup * 2 + 1], MarkType.Stop2);
    }

    [ScriptMethod(name: "指挥_P1A_线塔初始标点", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(3004|3005|3006|3451)$"],
        userControl: Debugging, suppress: 10000)]
    public async void Commander_P1A_线塔初始标点(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 != 1.1 || ev.SourceId == 0x00000000) return;
        var runId = _runId;

        await Task.Delay(150);
        if (runId != _runId || _top.当前阶段 != 1.1) return;

        lock (_pdCommander)
        {
            if (!FillP1BuffPriorities(sa, "指挥_P1A线塔")) return;
            _pdCommander.ActionCount = 1;
        }

        MarkP1ARound(sa, 1);
    }

    [ScriptMethod(name: "指挥_P1A_线塔轮次切换与清标", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3149[67])$"],
        userControl: Debugging, suppress: 2000)]
    public void Commander_P1A_线塔轮次切换与清标(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 != 1.1) return;

        int nextRound;
        lock (_pdCommander)
        {
            if (_pdCommander.Title != "指挥_P1A线塔") return;
            _pdCommander.AddActionCount();
            nextRound = _pdCommander.ActionCount;
            if (nextRound > 4)
                _pdCommander.Init("指挥_P1A结束");
        }

        if (nextRound <= 4)
            MarkP1ARound(sa, nextRound);
        else
            CommanderMarkClear(sa);
    }

    #endregion

    #region P1B 全能之主指挥

    [ScriptMethod(name: "指挥_P1B_全能之主标点", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(3004|3005|3006|3451)$"],
        userControl: Debugging, suppress: 10000)]
    public async void Commander_P1B_全能之主标点(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 != 1.2 || ev.SourceId == 0x00000000) return;
        var runId = _runId;

        await Task.Delay(150);
        if (runId != _runId || _top.当前阶段 != 1.2) return;

        int[] rankedKeys;
        string debugText;
        lock (_pdCommander)
        {
            if (!FillP1BuffPriorities(sa, "指挥_P1B全能之主")) return;
            rankedKeys = SnapshotCommanderRankedKeys();
            debugText = _pdCommander.ShowPriorities();
        }

        sa.DebugMsg(debugText);
        CommanderMarkClear(sa);
        MarkType[] highMarks = [MarkType.Attack1, MarkType.Attack2, MarkType.Attack3, MarkType.Attack4];
        MarkType[] lowMarks = [MarkType.Bind1, MarkType.Bind2, MarkType.Bind3, MarkType.Square];
        for (int i = 0; i < 4; i++)
        {
            CommanderMarkByIdx(sa, rankedKeys[i * 2], highMarks[i]);
            CommanderMarkByIdx(sa, rankedKeys[i * 2 + 1], lowMarks[i]);
        }
    }

    [ScriptMethod(name: "指挥_P1B_全能之主结束清标", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31504"],
        userControl: Debugging, suppress: 200)]
    public void Commander_P1B_全能之主结束清标(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 != 1.2) return;

        bool done;
        lock (_pdCommander)
        {
            if (_pdCommander.Title != "指挥_P1B全能之主") return;
            _pdCommander.AddActionCount();
            done = _pdCommander.ActionCount == 5;
            if (done)
                _pdCommander.Init("指挥_P1B结束");
        }

        if (done)
            CommanderMarkClear(sa);
    }

    [ScriptMethod(name: "指挥_P2_开场清标", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31552"],
        userControl: Debugging, suppress: 5000)]
    public void Commander_P2_开场清标(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode) return;
        CommanderMarkClear(sa);
    }

    #endregion

    #region P2A 协作程序指挥

    // 编码与 TopReborn.P2.cs 完全一致：
    // 个位=HTDH基础值(1..8)；十位=索尼图形(1圆/2叉/3角/4方)；百位=0左组/1右组；+500分摊搭档；+1000分摊点名源
    private bool _commanderP2AIsRemote;
    private bool _commanderP2ASonyReady;
    private bool _commanderP2AEyeLaserDone;
    private bool _commanderP2AStackHandled;

    private void InitCommanderP2A()
    {
        _pdCommander.Init("指挥_P2A索尼");
        _pdCommander.AddPriorities(HtdhBasePriorities);
        _commanderP2AIsRemote = false;
        _commanderP2ASonyReady = false;
        _commanderP2AEyeLaserDone = false;
        _commanderP2AStackHandled = false;
    }

    [ScriptMethod(name: "指挥_P2A_初始化", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31550"],
        userControl: Debugging)]
    public void Commander_P2A_初始化(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode) return;
        lock (_pdCommander)
            InitCommanderP2A();
    }

    [ScriptMethod(name: "指挥_P2A_协作程序索尼标点", eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:regex:^(01A[0123])$"],
        userControl: Debugging)]
    public async void Commander_P2A_协作程序索尼标点(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 != 2.1) return;
        var runId = _runId;

        var tidx = sa.GetPlayerIdIndex((uint)ev.TargetId);
        if (tidx < 0 || tidx >= _pdCommander.Entries.Count) return;

        // 索尼顺序：圆(416)->10, 叉(419)->20, 三角(417)->30, 方块(418)->40
        var priVal = ev.Id0() switch
        {
            416 => 10,
            419 => 20,
            417 => 30,
            418 => 40,
            _ => 0
        };
        if (priVal == 0) return;

        bool ready = false;
        lock (_pdCommander)
        {
            if (_pdCommander.Title != "指挥_P2A索尼")
                InitCommanderP2A();

            if (_pdCommander[tidx] >= 10) return;
            _pdCommander.AddPriority(tidx, priVal);
            _pdCommander.AddActionCount();
            if (_pdCommander.ActionCount != 8) return;

            int[] sonyCounts = new int[4];
            foreach (var entry in _pdCommander.Entries.Values)
            {
                int tens = entry.Value.GetDecimalDigit(1);
                if (tens is >= 1 and <= 4) sonyCounts[tens - 1]++;
            }
            if (sonyCounts.Any(c => c != 2))
            {
                InitCommanderP2A();
                return;
            }

            // 先取 4 对低优先级 Key 再统一 +100（百位 0=左组, 1=右组）
            int[] rightKeys =
            [
                _pdCommander.GetEntryAtRank(1).Key,
                _pdCommander.GetEntryAtRank(3).Key,
                _pdCommander.GetEntryAtRank(5).Key,
                _pdCommander.GetEntryAtRank(7).Key
            ];
            foreach (var key in rightKeys)
                _pdCommander.AddPriority(key, 100);

            ready = true;
        }

        if (!ready) return;

        const uint MID_GLITCH = 3427;
        const uint REMOTE_GLITCH = 3428;
        bool? detectedRemote = null;
        for (int attempt = 0; attempt < 20; attempt++)
        {
            if (runId != _runId || _top.当前阶段 != 2.1) return;
            for (int i = 0; i < sa.Data.PartyList.Count; i++)
            {
                var chara = GetPartyBattleChara(sa, i);
                if (chara == null) continue;
                if (chara.HasStatus(REMOTE_GLITCH))
                {
                    detectedRemote = true;
                    break;
                }
                if (chara.HasStatus(MID_GLITCH))
                {
                    detectedRemote = false;
                    break;
                }
            }
            if (detectedRemote.HasValue) break;
            await Task.Delay(50);
        }
        if (runId != _runId || _top.当前阶段 != 2.1) return;

        bool isRemote = detectedRemote ?? _top.P2.协作程序是远线;
        int[] rankedKeys;
        string debugText;
        lock (_pdCommander)
        {
            if (_pdCommander.Title != "指挥_P2A索尼") return;
            _commanderP2AIsRemote = isRemote;
            _commanderP2ASonyReady = true;
            rankedKeys = SnapshotCommanderRankedKeys();
            debugText = _pdCommander.ShowPriorities();
        }

        sa.DebugMsg(debugText);
        CommanderMarkClear(sa);
        MarkType[] leftMarks = [MarkType.Attack1, MarkType.Attack2, MarkType.Attack3, MarkType.Attack4];
        MarkType[] rightMarks = [MarkType.Bind1, MarkType.Bind2, MarkType.Bind3, MarkType.Square];
        for (int i = 0; i < 4; i++)
        {
            CommanderMarkByIdx(sa, rankedKeys[i], leftMarks[i]);
            int rightRank = isRemote ? (7 - i) : (4 + i);
            CommanderMarkByIdx(sa, rankedKeys[rightRank], rightMarks[i]);
        }
    }

    [ScriptMethod(name: "指挥_P2A_分摊点名记录", eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0064"],
        userControl: Debugging)]
    public void Commander_P2A_分摊点名记录(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 is not (2.1 or 2.15)) return;
        var tidx = sa.GetPlayerIdIndex((uint)ev.TargetId);
        if (tidx < 0 || tidx >= _pdCommander.Entries.Count) return;

        lock (_pdCommander)
        {
            if (_pdCommander.Title != "指挥_P2A索尼" || _pdCommander.ActionCount < 8) return;
            if (_pdCommander[tidx] >= 1000) return;

            _pdCommander.AddPriority(tidx, 1000);
            var icon = _pdCommander[tidx].GetDecimalDigit(1);
            foreach (var entry in _pdCommander.Entries.Values)
            {
                if (entry.Key == tidx) continue;
                if (entry.Value.GetDecimalDigit(1) != icon) continue;
                _pdCommander.AddPriority(entry.Key, 500);
            }
            _pdCommander.AddActionCount();
        }

        TryResolveP2AStackMarks(sa);
    }

    [ScriptMethod(name: "指挥_P2A_眼睛激光后分摊标点", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31521"],
        userControl: Debugging, suppress: 5000)]
    public void Commander_P2A_眼睛激光后分摊标点(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 is not (2.1 or 2.15)) return;

        lock (_pdCommander)
            _commanderP2AEyeLaserDone = true;

        TryResolveP2AStackMarks(sa);
    }

    private void TryResolveP2AStackMarks(ScriptAccessory sa)
    {
        int swapToLeft = -1;
        int swapToRight = -1;
        string debugText;

        lock (_pdCommander)
        {
            if (_pdCommander.Title != "指挥_P2A索尼" || !_commanderP2ASonyReady || !_commanderP2AEyeLaserDone)
                return;
            if (_pdCommander.ActionCount != 10 || _commanderP2AStackHandled)
                return;

            _commanderP2AStackHandled = true;
            bool bothAtRight = _pdCommander.GetEntryAtRank(1, true).Value.GetDecimalDigit(2) == 1;
            bool bothAtLeft = _pdCommander.GetEntryAtRank(0, true).Value.GetDecimalDigit(2) == 0;

            if (bothAtLeft)
            {
                swapToLeft = _pdCommander.GetEntryAtRank(5).Key;
                swapToRight = _pdCommander.GetEntryAtRank(7).Key;
            }
            else if (bothAtRight)
            {
                swapToLeft = _pdCommander.GetEntryAtRank(_commanderP2AIsRemote ? 6 : 7).Key;
                swapToRight = _pdCommander.GetEntryAtRank(_commanderP2AIsRemote ? 4 : 5).Key;
            }

            debugText = _pdCommander.ShowPriorities();
        }

        sa.DebugMsg(debugText);
        // 先清除索尼阶段的 8 个头标；若无需换位则保持无标
        CommanderMarkClear(sa);
        if (swapToLeft >= 0 && swapToRight >= 0)
        {
            CommanderMarkByIdx(sa, swapToLeft, MarkType.Attack1);
            CommanderMarkByIdx(sa, swapToRight, MarkType.Bind1);
        }
    }

    [ScriptMethod(name: "指挥_P2A_分摊结束清标", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31526"],
        userControl: Debugging, suppress: 5000)]
    public void Commander_P2A_分摊结束清标(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 != 2.15) return;
        CommanderMarkClear(sa);
    }

    [ScriptMethod(name: "指挥_P2B_开场清标", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31544"],
        userControl: Debugging, suppress: 5000)]
    public void Commander_P2B_开场清标(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode) return;
        CommanderMarkClear(sa);
    }

    #endregion

    #region P2C 转场指挥

    [ScriptMethod(name: "指挥_P2C_转场标点", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:3426"],
        userControl: Debugging, suppress: 10000)]
    public async void Commander_P2C_转场标点(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 != 2.5) return;
        var runId = _runId;

        await Task.Delay(150);
        if (runId != _runId || _top.当前阶段 != 2.5) return;

        const uint SPREAD_STATUS = 3425;
        const uint STACK_STATUS = 3426;

        int[] rankedKeys;
        string debugText;
        lock (_pdCommander)
        {
            // 分散(+10) -> 攻1~4；分摊(+100) -> 锁1~2；闲人(+200) -> 禁1~2
            _pdCommander.Init("指挥_P2C转场");
            _pdCommander.AddPriorities(ThdBasePriorities);

            int spreadCount = 0, stackCount = 0, idleCount = 0;
            for (int i = 0; i < sa.Data.PartyList.Count; i++)
            {
                var chara = GetPartyBattleChara(sa, i);
                if (chara == null) continue;
                if (chara.HasStatus(SPREAD_STATUS))
                {
                    _pdCommander.AddPriority(i, 10);
                    spreadCount++;
                }
                else if (chara.HasStatus(STACK_STATUS))
                {
                    _pdCommander.AddPriority(i, 100);
                    stackCount++;
                }
                else
                {
                    _pdCommander.AddPriority(i, 200);
                    idleCount++;
                }
            }

            if (spreadCount != 4 || stackCount != 2 || idleCount != 2)
            {
                sa.DebugMsg($"[指挥] P2C人数异常：分散={spreadCount}, 分摊={stackCount}, 闲人={idleCount}");
                return;
            }

            rankedKeys = SnapshotCommanderRankedKeys();
            debugText = _pdCommander.ShowPriorities();
        }

        sa.DebugMsg(debugText);
        CommanderMarkByRankList(sa, rankedKeys, StandardEightMarks);
    }

    [ScriptMethod(name: "指挥_P2C_转场结束清标", eventType: EventTypeEnum.Targetable, eventCondition: ["DataId:15717"],
        userControl: Debugging, suppress: 5000)]
    public void Commander_P2C_转场结束清标(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 != 2.5) return;
        CommanderMarkClear(sa);
    }

    [ScriptMethod(name: "指挥_P3A_开场清标", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31573"],
        userControl: Debugging, suppress: 5000)]
    public void Commander_P3A_开场清标(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode) return;
        CommanderMarkClear(sa);
    }

    #endregion

    #region P3B 小电视指挥

    [ScriptMethod(name: "指挥_P3B_小电视标点", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(345[23])$"],
        userControl: Debugging, suppress: 10000)]
    public async void Commander_P3B_小电视标点(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 != 3.1) return;
        var runId = _runId;

        await Task.Delay(150);
        if (runId != _runId || _top.当前阶段 != 3.1) return;

        const uint CANNON_RIGHT = 3452;
        const uint CANNON_LEFT = 3453;

        int[] rankedKeys;
        string debugText;
        lock (_pdCommander)
        {
            // HTDH 基础值(1~8)；小电视(+100) -> 锁1~3；无电视 -> 攻1~5
            _pdCommander.Init("指挥_P3B小电视");
            _pdCommander.AddPriorities(HtdhBasePriorities);

            int cannonCount = 0;
            for (int i = 0; i < sa.Data.PartyList.Count; i++)
            {
                var chara = GetPartyBattleChara(sa, i);
                if (chara == null) continue;
                if (chara.HasStatusAny([CANNON_RIGHT, CANNON_LEFT]))
                {
                    _pdCommander.AddPriority(i, 100);
                    cannonCount++;
                }
            }

            if (sa.Data.PartyList.Count != 8 || cannonCount != 3)
            {
                sa.DebugMsg($"[指挥] P3B人数异常：小队={sa.Data.PartyList.Count}, 小电视={cannonCount}");
                return;
            }

            rankedKeys = SnapshotCommanderRankedKeys();
            debugText = _pdCommander.ShowPriorities();
        }

        sa.DebugMsg(debugText);
        MarkType[] p3bMarks =
        [
            MarkType.Attack1, MarkType.Attack2, MarkType.Attack3, MarkType.Attack4, MarkType.Attack5,
            MarkType.Bind1, MarkType.Bind2, MarkType.Bind3
        ];
        CommanderMarkByRankList(sa, rankedKeys, p3bMarks);
    }

    [ScriptMethod(name: "指挥_P3B_小电视结束清标", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3159[56])$"],
        userControl: Debugging, suppress: 5000)]
    public async void Commander_P3B_小电视结束清标(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 != 3.1) return;
        var runId = _runId;

        // 扫描判定完成后延迟 1s 清标（此时欧米茄进入“离子流出”读条阶段，同时避免高输出提前击杀漏清标）
        await Task.Delay(1000);
        if (runId != _runId || _top.当前阶段 != 3.1) return;
        CommanderMarkClear(sa);
    }

    [ScriptMethod(name: "指挥_P4_开场清标", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31559"],
        userControl: Debugging, suppress: 5000)]
    public void Commander_P4_开场清标(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode) return;
        CommanderMarkClear(sa);
    }

    #endregion

    #region P4 蓝屏分摊指挥

    [ScriptMethod(name: "指挥_P4_分摊每轮重置与清标", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3161[05])$"],
        userControl: Debugging, suppress: 1000)]
    public void Commander_P4_分摊每轮重置与清标(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 != 4) return;

        lock (_pdCommander)
        {
            _pdCommander.Init("指挥_P4分摊");
            _pdCommander.AddPriorities(P4BasePriorities);
        }

        if (ev.ActionId == 31615)
            CommanderMarkClear(sa);
    }

    [ScriptMethod(name: "指挥_P4_分摊换位标点", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:22393"],
        userControl: Debugging)]
    public void Commander_P4_分摊换位标点(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 != 4) return;
        var tidx = sa.GetPlayerIdIndex((uint)ev.TargetId);
        if (tidx < 0 || tidx >= _pdCommander.Entries.Count) return;

        int swapToLeft = -1;
        int swapToRight = -1;
        string debugText;
        lock (_pdCommander)
        {
            if (_pdCommander.Title != "指挥_P4分摊")
            {
                _pdCommander.Init("指挥_P4分摊");
                _pdCommander.AddPriorities(P4BasePriorities);
            }

            if (_pdCommander[tidx] >= 10) return;
            _pdCommander.AddPriority(tidx, 10);
            _pdCommander.AddActionCount();
            if (_pdCommander.ActionCount != 2) return;

            var stackLow = _pdCommander.GetEntryAtRank(6);
            var stackHigh = _pdCommander.GetEntryAtRank(7);
            bool bothLeft = stackHigh.Value <= 14;
            bool bothRight = stackLow.Value >= 15;

            if (bothLeft)
            {
                swapToLeft = _pdCommander.GetEntryAtRank(2).Key;   // D2 (基础值5)
                swapToRight = stackHigh.Key;
            }
            else if (bothRight)
            {
                swapToLeft = stackLow.Key;
                swapToRight = _pdCommander.GetEntryAtRank(3).Key;  // D1 (基础值4)
            }

            debugText = _pdCommander.ShowPriorities();
        }

        sa.DebugMsg(debugText);
        if (swapToLeft < 0 || swapToRight < 0) return;

        CommanderMarkClear(sa);
        CommanderMarkByIdx(sa, swapToLeft, MarkType.Attack1);
        CommanderMarkByIdx(sa, swapToRight, MarkType.Bind1);
    }

    [ScriptMethod(name: "指挥_P5_开场清标", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31621"],
        userControl: Debugging, suppress: 5000)]
    public void Commander_P5_开场清标(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode) return;
        CommanderMarkClear(sa);
    }

    #endregion

    #region P5A1 一运指挥

    [ScriptMethod(name: "指挥_P5A1_一运标点", eventType: EventTypeEnum.Tether, eventCondition: ["Id:00C9"],
        userControl: Debugging, suppress: 10000)]
    public async void Commander_P5A1_一运标点(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 != 5.1) return;
        var runId = _runId;

        await Task.Delay(200);
        if (runId != _runId || _top.当前阶段 != 5.1) return;

        const uint FAR_TETHER_ID = 0x00C9;
        List<(int A, int B)> farPairs = [];
        HashSet<int> farSet = [];

        for (int i = 0; i < sa.Data.PartyList.Count; i++)
        {
            if (farSet.Contains(i)) continue;
            var chara = GetPartyBattleChara(sa, i);
            if (chara == null) continue;

            var targets = sa.GetTetherSource(chara, FAR_TETHER_ID);
            foreach (var targetId in targets)
            {
                var partnerIdx = sa.GetPlayerIdIndex((uint)targetId);
                if (partnerIdx < 0 || partnerIdx == i || farSet.Contains(partnerIdx)) continue;

                int high = Math.Min(i, partnerIdx);
                int low = Math.Max(i, partnerIdx);
                farPairs.Add((high, low));
                farSet.Add(high);
                farSet.Add(low);
                break;
            }
        }

        if (farPairs.Count != 2 || sa.Data.PartyList.Count != 8)
        {
            sa.DebugMsg($"[指挥] P5A1分组异常：远线对={farPairs.Count}, 小队={sa.Data.PartyList.Count}");
            return;
        }

        farPairs = farPairs.OrderBy(p => p.A).ToList();

        int[] rankedKeys;
        string debugText;
        lock (_pdCommander)
        {
            // 近线 0..7 (<1000) -> 攻1~4；远线第1对(+1000) -> 锁1(+无标)；远线第2对(+2000) -> 锁2(+无标)
            _pdCommander.Init("指挥_P5A1一运");
            _pdCommander.AddPriorities(ThdBasePriorities);
            _pdCommander.AddPriority(farPairs[0].A, 1000);
            _pdCommander.AddPriority(farPairs[0].B, 1000);
            _pdCommander.AddPriority(farPairs[1].A, 2000);
            _pdCommander.AddPriority(farPairs[1].B, 2000);

            rankedKeys = SnapshotCommanderRankedKeys();
            debugText = _pdCommander.ShowPriorities();
        }

        sa.DebugMsg(debugText);
        CommanderMarkClear(sa);
        MarkType[] atkMarks = [MarkType.Attack1, MarkType.Attack2, MarkType.Attack3, MarkType.Attack4];
        for (int i = 0; i < 4; i++)
            CommanderMarkByIdx(sa, rankedKeys[i], atkMarks[i]);

        // 远线每对只标高优先级一人（锁1/锁2），搭档留空以适配 P5A1_一运_记录头标
        CommanderMarkByIdx(sa, rankedKeys[4], MarkType.Bind1);
        CommanderMarkByIdx(sa, rankedKeys[6], MarkType.Bind2);
    }

    [ScriptMethod(name: "指挥_P5A_一传结束清标", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3163[67])$"],
        userControl: Debugging, suppress: 5000)]
    public void Commander_P5A_一传结束清标(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 != 5.15) return;
        CommanderMarkClear(sa);
    }

    [ScriptMethod(name: "指挥_P5B_开场清标", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:32788"],
        userControl: Debugging, suppress: 5000)]
    public void Commander_P5B_开场清标(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode) return;
        lock (_pdCommander)
        {
            _pdCommander.Init("指挥_P5B1二运");
            _pdCommander.AddPriorities(ThdBasePriorities);
        }
        CommanderMarkClear(sa);
    }

    #endregion

    #region P5B1 二运指挥

    [ScriptMethod(name: "指挥_P5B1_二运索尼标点", eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:regex:^(01A[0123])$"],
        userControl: Debugging)]
    public async void Commander_P5B1_二运索尼标点(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 != 5.2) return;
        var runId = _runId;

        var tidx = sa.GetPlayerIdIndex((uint)ev.TargetId);
        if (tidx < 0 || tidx >= _pdCommander.Entries.Count) return;

        // 二运索尼顺序：圆(416)->10, 三角(417)->20, 方块(418)->30, 叉(419)->40
        var priVal = ev.Id0() switch
        {
            416 => 10,
            417 => 20,
            418 => 30,
            419 => 40,
            _ => 0
        };
        if (priVal == 0) return;

        bool ready = false;
        lock (_pdCommander)
        {
            if (_pdCommander.Title != "指挥_P5B1二运")
            {
                _pdCommander.Init("指挥_P5B1二运");
                _pdCommander.AddPriorities(ThdBasePriorities);
            }

            if (_pdCommander[tidx] >= 10) return;
            _pdCommander.AddPriority(tidx, priVal);
            _pdCommander.AddActionCount();
            if (_pdCommander.ActionCount == 8)
                ready = true;
        }

        if (!ready) return;
        await Task.Delay(50);
        if (runId != _runId || _top.当前阶段 != 5.2) return;

        int[] rankedKeys;
        string debugText;
        lock (_pdCommander)
        {
            if (_pdCommander.Title != "指挥_P5B1二运" || _pdCommander.ActionCount != 8) return;

            int[] sonyCounts = new int[4];
            foreach (var entry in _pdCommander.Entries.Values)
            {
                int tens = entry.Value.GetDecimalDigit(1);
                if (tens is >= 1 and <= 4) sonyCounts[tens - 1]++;
            }
            if (sonyCounts.Any(c => c != 2))
            {
                _pdCommander.Init("指挥_P5B1二运");
                _pdCommander.AddPriorities(ThdBasePriorities);
                return;
            }

            rankedKeys = SnapshotCommanderRankedKeys();
            debugText = _pdCommander.ShowPriorities();
        }

        sa.DebugMsg(debugText);
        CommanderMarkClear(sa);
        MarkType[] highMarks = [MarkType.Attack1, MarkType.Attack2, MarkType.Attack3, MarkType.Attack4];
        MarkType[] lowMarks = [MarkType.Bind1, MarkType.Bind2, MarkType.Bind3, MarkType.Square];
        for (int i = 0; i < 4; i++)
        {
            CommanderMarkByIdx(sa, rankedKeys[i * 2], highMarks[i]);
            CommanderMarkByIdx(sa, rankedKeys[i * 2 + 1], lowMarks[i]);
        }
    }

    [ScriptMethod(name: "指挥_P5B1_八方结束清标", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31603"],
        userControl: Debugging, suppress: 5000)]
    public void Commander_P5B1_八方结束清标(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 is not (5.2 or 5.21)) return;
        CommanderMarkClear(sa);
    }

    #endregion

    #region P5B2 二传 / P5C2 三传 / P5C3 四传指挥

    private const uint STATUS_NEAR_WORLD = 3442;
    private const uint STATUS_DISTANT_WORLD = 3443;
    private const uint STATUS_DYNAMIS = 3444;
    private const uint STATUS_FIRST_IN_LINE = 3004;
    private const uint STATUS_SECOND_IN_LINE = 3005;

    [ScriptMethod(name: "指挥_P5B2_二传标点", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(344[23])$"],
        userControl: Debugging, suppress: 10000)]
    public async void Commander_P5B2_二传标点(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 != 5.25) return;
        var runId = _runId;

        await Task.Delay(150);
        if (runId != _runId || _top.当前阶段 != 5.25) return;

        int[] rankedKeys;
        string debugText;
        lock (_pdCommander)
        {
            // 非世界：+潜能量*10 (<100) -> 攻1~4/锁1~2；近世界(+100) -> 禁1；远世界(+200) -> 禁2
            _pdCommander.Init("指挥_P5B2二传");
            _pdCommander.AddPriorities(ThdBasePriorities);

            int nearCount = 0, distantCount = 0, otherCount = 0;
            for (int i = 0; i < sa.Data.PartyList.Count; i++)
            {
                var chara = GetPartyBattleChara(sa, i);
                if (chara == null) continue;
                if (chara.HasStatus(STATUS_NEAR_WORLD))
                {
                    _pdCommander.AddPriority(i, 100);
                    nearCount++;
                }
                else if (chara.HasStatus(STATUS_DISTANT_WORLD))
                {
                    _pdCommander.AddPriority(i, 200);
                    distantCount++;
                }
                else
                {
                    _pdCommander.AddPriority(i, sa.GetStatusStackCount(chara, STATUS_DYNAMIS) * 10);
                    otherCount++;
                }
            }

            if (nearCount != 1 || distantCount != 1 || otherCount != 6)
            {
                sa.DebugMsg($"[指挥] P5B2状态异常：近={nearCount}, 远={distantCount}, 其余={otherCount}");
                return;
            }

            rankedKeys = SnapshotCommanderRankedKeys();
            debugText = _pdCommander.ShowPriorities();
        }

        sa.DebugMsg(debugText);
        CommanderMarkByRankList(sa, rankedKeys, StandardEightMarks);
    }

    [ScriptMethod(name: "指挥_P5B2_二传结束清标", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(31625|33040)$"],
        userControl: Debugging, suppress: 5000)]
    public void Commander_P5B2_二传结束清标(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 != 5.25) return;
        CommanderMarkClear(sa);
    }

    [ScriptMethod(name: "指挥_P5C_开场清标", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:32789"],
        userControl: Debugging, suppress: 5000)]
    public void Commander_P5C_开场清标(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode) return;
        CommanderMarkClear(sa);
    }

    [ScriptMethod(name: "指挥_P5C2_三传标点", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(3163[89])$"],
        userControl: Debugging, suppress: 10000)]
    public void Commander_P5C2_三传标点(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 != 5.35) return;

        int[] rankedKeys;
        string debugText;
        lock (_pdCommander)
        {
            // 一传近(+10)/远(+20) -> 攻1/2；其余(+1000 + 潜能量*100 + 二麻*10) -> 攻3~4/锁1~2/禁1~2
            _pdCommander.Init("指挥_P5C2三传");
            _pdCommander.AddPriorities(ThdBasePriorities);

            int nearCount = 0, distantCount = 0, otherCount = 0;
            for (int i = 0; i < sa.Data.PartyList.Count; i++)
            {
                var chara = GetPartyBattleChara(sa, i);
                if (chara == null) continue;
                if (chara.HasStatus(STATUS_NEAR_WORLD) && chara.HasStatus(STATUS_FIRST_IN_LINE))
                {
                    _pdCommander.AddPriority(i, 10);
                    nearCount++;
                }
                else if (chara.HasStatus(STATUS_DISTANT_WORLD) && chara.HasStatus(STATUS_FIRST_IN_LINE))
                {
                    _pdCommander.AddPriority(i, 20);
                    distantCount++;
                }
                else
                {
                    int dynamis = sa.GetStatusStackCount(chara, STATUS_DYNAMIS);
                    int secondAdd = chara.HasStatus(STATUS_SECOND_IN_LINE) ? 10 : 0;
                    _pdCommander.AddPriority(i, 1000 + dynamis * 100 + secondAdd);
                    otherCount++;
                }
            }

            if (nearCount != 1 || distantCount != 1 || otherCount != 6)
            {
                sa.DebugMsg($"[指挥] P5C2状态异常：近={nearCount}, 远={distantCount}, 其余={otherCount}");
                return;
            }

            rankedKeys = SnapshotCommanderRankedKeys();
            debugText = _pdCommander.ShowPriorities();
        }

        sa.DebugMsg(debugText);
        CommanderMarkByRankList(sa, rankedKeys, StandardEightMarks);
    }

    [ScriptMethod(name: "指挥_P5C2_三传结束清标", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3163[89])$"],
        userControl: Debugging, suppress: 5000)]
    public void Commander_P5C2_三传结束清标(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 is not (5.35 or 5.38)) return;
        CommanderMarkClear(sa);
    }

    [ScriptMethod(name: "指挥_P5C3_四传标点", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:32374"],
        userControl: Debugging, suppress: 10000)]
    public void Commander_P5C3_四传标点(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 != 5.38) return;

        int[] rankedKeys;
        string debugText;
        lock (_pdCommander)
        {
            // 二传近(+10)/远(+20) -> 攻1/2；其余(+1000 + 潜能量*100) -> 攻3~4/锁1~2/禁1~2
            _pdCommander.Init("指挥_P5C3四传");
            _pdCommander.AddPriorities(ThdBasePriorities);

            int nearCount = 0, distantCount = 0, otherCount = 0;
            for (int i = 0; i < sa.Data.PartyList.Count; i++)
            {
                var chara = GetPartyBattleChara(sa, i);
                if (chara == null) continue;
                if (chara.HasStatus(STATUS_NEAR_WORLD) && chara.HasStatus(STATUS_SECOND_IN_LINE))
                {
                    _pdCommander.AddPriority(i, 10);
                    nearCount++;
                }
                else if (chara.HasStatus(STATUS_DISTANT_WORLD) && chara.HasStatus(STATUS_SECOND_IN_LINE))
                {
                    _pdCommander.AddPriority(i, 20);
                    distantCount++;
                }
                else
                {
                    int dynamis = sa.GetStatusStackCount(chara, STATUS_DYNAMIS);
                    _pdCommander.AddPriority(i, 1000 + dynamis * 100);
                    otherCount++;
                }
            }

            if (nearCount != 1 || distantCount != 1 || otherCount != 6)
            {
                sa.DebugMsg($"[指挥] P5C3状态异常：近={nearCount}, 远={distantCount}, 其余={otherCount}");
                return;
            }

            rankedKeys = SnapshotCommanderRankedKeys();
            debugText = _pdCommander.ShowPriorities();
        }

        sa.DebugMsg(debugText);
        CommanderMarkByRankList(sa, rankedKeys, StandardEightMarks);
    }

    [ScriptMethod(name: "指挥_P5C3_四传结束清标", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:32374"],
        userControl: Debugging, suppress: 5000)]
    public void Commander_P5C3_四传结束清标(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode || _top.当前阶段 is not (5.38 or 5.39)) return;
        CommanderMarkClear(sa);
    }

    [ScriptMethod(name: "指挥_P6_开场清标", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31649"],
        userControl: Debugging, suppress: 5000)]
    public void Commander_P6_开场清标(Event ev, ScriptAccessory sa)
    {
        if (!CommanderMode) return;
        CommanderMarkClear(sa);
    }

    #endregion
}
