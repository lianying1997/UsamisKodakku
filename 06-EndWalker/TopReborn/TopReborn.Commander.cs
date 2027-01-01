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
using static KodakkuAssist.Module.GameOperate.MarkType;

namespace UsamisKodakku.Scripts._06_EndWalker.TopReborn;

public partial class TopReborn
{
    [UserSetting("启用指挥模式（自动为小队成员标点）")]
    public bool CommanderMode
    {
        get => _commanderMode;
        set
        {
            lock (_stateLock)
            {
                _commanderMode = value;
                if (value)
                {
                    return;
                }
                _markRequests.Clear();
                _activeMarkMechanic = null; // 交给其他指挥后，即使重新开启也不清前一轮的标。
            }
        }
    }
    private volatile bool _commanderMode = false;

    // 职能索引：0=MT, 1=ST, 2=H1, 3=H2, 4=D1, 5=D2, 6=D3, 7=D4
    // 与 P1A/P1B/P2A/P3B 一致：H1(1) < MT(2) < ST(3) < D1(4) < D2(5) < D3(6) < D4(7) < H2(8)
    private static readonly List<int> HtdhBasePriorities = [2, 3, 1, 8, 4, 5, 6, 7];
    // 与 P2C/P5 一致：MT < ST < H1 < H2 < D1 < D2 < D3 < D4
    private static readonly List<int> ThdBasePriorities = [0, 1, 2, 3, 4, 5, 6, 7];
    // 与 P4 一致：左半 MT(1)<D3(2)<H1(3)<D1(4)，右半 D2(5)<H2(6)<D4(7)<ST(8)
    private static readonly List<int> P4BasePriorities = [1, 8, 3, 6, 4, 5, 2, 7];

    private const uint STATUS_P2C_SPREAD = 3425;
    private const uint STATUS_P2C_STACK = 3426;
    private const uint STATUS_MONITOR_RIGHT = 3452;
    private const uint STATUS_MONITOR_LEFT = 3453;
    private const uint STATUS_NEAR_WORLD = 3442;
    private const uint STATUS_DISTANT_WORLD = 3443;
    private const uint STATUS_DYNAMIS = 3444;
    private const uint STATUS_FIRST_IN_LINE = 3004;
    private const uint STATUS_SECOND_IN_LINE = 3005;

    private enum CommanderMechanic
    {
        P1ATowerTether,  // P1A 线塔
        P1BPantokrator,  // P1B 全能之主
        P2ASony,         // P2A 索尼
        P2AStackSwap,    // P2A 分摊换位
        P2CTransition,   // P2C 转场
        P3BMonitor,      // P3B 小电视
        P4BlueScreen,    // P4 蓝屏分摊换位
        P5ADelta,        // P5 一运
        P5BSigma,        // P5 二运八方
        P5BPass2,        // P5 二传
        P5CPass3,        // P5 三传
        P5CPass4         // P5 四传
    }

    private sealed record CommanderMarkPlan(int[] Players, MarkType[] Marks);

    private static readonly MarkType[] StandardEightMarks =
        [Attack1, Attack2, Attack3, Attack4, Bind1, Bind2, Stop1, Stop2];
    private static readonly MarkType[] PairGroupMarks =
        [Attack1, Bind1, Attack2, Bind2, Attack3, Bind3, Attack4, Square];
    private static readonly MarkType[] P1ARoundMarks =
        [Attack1, Attack2, Stop1, Stop2];
    private static readonly MarkType[] MonitorMarks =
        [Attack1, Attack2, Attack3, Attack4, Attack5, Bind1, Bind2, Bind3];
    private static readonly MarkType[] SigmaMarks =
        [Attack1, Attack2, Attack3, Attack4, Bind1, Bind2, Bind3, Circle];

    // 每次 Init 清空。后台记录与开关回调顺序不固定，方案和请求同时就绪才发标。
    private readonly Dictionary<CommanderMechanic, CommanderMarkPlan> _markPlans = [];
    private readonly HashSet<CommanderMechanic> _markRequests = [];
    private readonly HashSet<CommanderMechanic> _completedMechanics = [];
    private readonly HashSet<CommanderMechanic> _triggeredSolvers = [];
    private readonly PriorityDict _pdCommander = new();
    private CommanderMechanic? _activeMarkMechanic;
    private uint[] _markedParty = [];
    private int _p1ATowerMarkRound;

    private static IBattleChara? GetPartyBattleChara(ScriptAccessory sa, int idx)
    {
        if (idx < 0 || idx >= sa.Data.PartyList.Count)
        {
            return null;
        }
        return sa.GetById(sa.Data.PartyList[idx]) as IBattleChara;
    }

    private void ResetCommanderState(ScriptAccessory sa)
    {
        if (_activeMarkMechanic.HasValue)
        {
            FinishCommanderMarking(sa, _activeMarkMechanic.Value);
        }
        _triggeredSolvers.Clear();
        _markPlans.Clear();
        _markRequests.Clear();
        _completedMechanics.Clear();
        _pdCommander.Init("指挥初始化");
        _p1ATowerMarkRound = 0;
    }

    private bool IsCurrentMechanic(CommanderMechanic mechanic)
    {
        double phase = _top.当前阶段;
        switch (mechanic)
        {
            case CommanderMechanic.P1ATowerTether:
                return phase == 1.1;
            case CommanderMechanic.P1BPantokrator:
                return phase == 1.2;
            case CommanderMechanic.P2ASony:
            case CommanderMechanic.P2AStackSwap:
                return phase == 2.1 || phase == 2.15;
            case CommanderMechanic.P2CTransition:
                return phase == 2.5;
            case CommanderMechanic.P3BMonitor:
                return phase == 3.1;
            case CommanderMechanic.P4BlueScreen:
                return phase == 4;
            case CommanderMechanic.P5ADelta:
                return phase == 5.1;
            case CommanderMechanic.P5BSigma:
                return phase == 5.2;
            case CommanderMechanic.P5BPass2:
                return phase == 5.25;
            case CommanderMechanic.P5CPass3:
                return phase == 5.3 || phase == 5.35;
            case CommanderMechanic.P5CPass4:
                return phase == 5.38;
            default:
                return false;
        }
    }

    private void RequestCommanderMark(ScriptAccessory sa, CommanderMechanic mechanic)
    {
        lock (_stateLock)
        {
            if (!CommanderMode || !IsCurrentMechanic(mechanic) || _completedMechanics.Contains(mechanic))
            {
                return;
            }
            if (_markRequests.Add(mechanic))
            {
                TryApplyCommanderMarks(sa, mechanic);
            }
        }
    }

    // 调用者持有 _stateLock。保留求解结果供指路兜底，不用模拟标覆盖实际 Marker。
    private void PublishCommanderPlan(
        ScriptAccessory sa,
        CommanderMechanic mechanic,
        int[] players,
        MarkType[] marks)
    {
        if (_completedMechanics.Contains(mechanic))
        {
            return;
        }
        if (_markPlans.TryAdd(mechanic, new CommanderMarkPlan(players, marks)))
        {
            TryApplyCommanderMarks(sa, mechanic);
        }
    }

    private static bool IsValidEightPlayerParty(IReadOnlyList<uint> party)
    {
        if (party.Count != 8)
        {
            return false;
        }
        for (int i = 0; i < party.Count; i++)
        {
            uint id = party[i];
            if (id == 0 || id == 0xE0000000)
            {
                return false;
            }
            for (int j = i + 1; j < party.Count; j++)
            {
                if (party[j] == id)
                {
                    return false;
                }
            }
        }
        return true;
    }

    private static bool IsValidMarkPlan(CommanderMarkPlan plan)
    {
        if (plan.Players.Length == 0 || plan.Players.Length != plan.Marks.Length)
        {
            return false;
        }
        for (int i = 0; i < plan.Players.Length; i++)
        {
            int playerIdx = plan.Players[i];
            if (playerIdx < 0 || playerIdx >= 8)
            {
                return false;
            }
            for (int j = i + 1; j < plan.Players.Length; j++)
            {
                if (plan.Players[j] == playerIdx || plan.Marks[j] == plan.Marks[i])
                {
                    return false;
                }
            }
        }
        return true;
    }

    private void TryApplyCommanderMarks(ScriptAccessory sa, CommanderMechanic mechanic)
    {
        if (!CommanderMode || !IsCurrentMechanic(mechanic) || !_markRequests.Contains(mechanic))
        {
            return;
        }
        if (!_markPlans.TryGetValue(mechanic, out var plan))
        {
            return;
        }

        var party = sa.Data.PartyList;
        if (!IsValidEightPlayerParty(party))
        {
            return;
        }
        if (mechanic == CommanderMechanic.P2AStackSwap && _activeMarkMechanic != CommanderMechanic.P2ASony)
        {
            return;
        }
        if (_activeMarkMechanic.HasValue && !_markedParty.SequenceEqual(party))
        {
            return;
        }
        if (!IsValidMarkPlan(plan))
        {
            return;
        }

        _markRequests.Remove(mechanic);
        _completedMechanics.Add(mechanic);

        if (mechanic == CommanderMechanic.P1ATowerTether && _activeMarkMechanic == mechanic)
        {
            sa.MarkClear(localString: Debugging);
        }

        _markedParty = party.ToArray();
        for (int i = 0; i < plan.Players.Length; i++)
        {
            if (!CommanderMode || !_markedParty.SequenceEqual(party))
            {
                return;
            }
            sa.MarkPlayerByIdx(plan.Players[i], plan.Marks[i], localString: Debugging);
            _activeMarkMechanic = mechanic == CommanderMechanic.P2AStackSwap
                ? CommanderMechanic.P2ASony
                : mechanic;
        }

        if (mechanic == CommanderMechanic.P2ASony)
        {
            TryApplyCommanderMarks(sa, CommanderMechanic.P2AStackSwap);
        }
    }

    // 外部头标优先。未收齐时只读后台方案，不修改实标字典。
    private int GetMarkerOrPlanRank(CommanderMechanic mechanic, int playerIndex)
    {
        lock (_pd)
        {
            if (_pd.ActionCount == 8 && IsCurrentMechanic(mechanic))
            {
                return _pd.GetRankOfKey(playerIndex);
            }
        }
        lock (_stateLock)
        {
            if (_markPlans.TryGetValue(mechanic, out var plan))
            {
                return Array.IndexOf(plan.Players, playerIndex);
            }
            return -1;
        }
    }

    private void FinishCommanderMarking(ScriptAccessory sa, CommanderMechanic mechanic)
    {
        lock (_stateLock)
        {
            if (IsCurrentMechanic(mechanic))
            {
                _completedMechanics.Add(mechanic);
            }
            _markRequests.Remove(mechanic);
            if (_activeMarkMechanic != mechanic)
            {
                return;
            }
            _activeMarkMechanic = null;
            if (CommanderMode && _markedParty.SequenceEqual(sa.Data.PartyList))
            {
                sa.MarkClear(localString: Debugging);
            }
        }
    }

    // P1 的初始标直接使用本体发布的分组。结算后预告下一轮，早于新塔出现。
    private void PublishP1CommanderPlan(ScriptAccessory sa)
    {
        var groups = _top.P1.麻将分组;
        if (groups.Length != 4)
        {
            return;
        }

        if (_top.当前阶段 == 1.2)
        {
            int[] players = new int[8];
            for (int i = 0; i < 4; i++)
            {
                players[i * 2] = groups[i].HighPriorityPlayer;
                players[i * 2 + 1] = groups[i].LowPriorityPlayer;
            }
            PublishCommanderPlan(sa, CommanderMechanic.P1BPantokrator, players, PairGroupMarks);
        }
        else if (_p1ATowerMarkRound == 0)
        {
            PublishP1ATowerRoundPlan(sa, 1);
        }
    }

    private void PublishP1ATowerRoundPlan(ScriptAccessory sa, int round)
    {
        _p1ATowerMarkRound = round;
        var groups = _top.P1.麻将分组;
        P1MahjongGroup? towerGroup = null;
        P1MahjongGroup? tetherGroup = null;

        foreach (var group in groups)
        {
            if (group.TowerRound == round)
            {
                towerGroup = group;
            }
            if (group.TetherRound == round)
            {
                tetherGroup = group;
            }
        }

        if (towerGroup == null || tetherGroup == null)
        {
            return;
        }

        int[] players =
        [
            towerGroup.HighPriorityPlayer,
            towerGroup.LowPriorityPlayer,
            tetherGroup.HighPriorityPlayer,
            tetherGroup.LowPriorityPlayer
        ];
        PublishCommanderPlan(sa, CommanderMechanic.P1ATowerTether, players, P1ARoundMarks);
    }

    private void TryMarkP2A(ScriptAccessory sa)
    {
        var collab = _top.P2.协作;
        if (!collab.IsRemote.HasValue || collab.SonyPositions.Length != 8)
        {
            return;
        }

        bool isRemote = collab.IsRemote.Value;
        if (!_markPlans.ContainsKey(CommanderMechanic.P2ASony))
        {
            var leftGroup = new List<P2ASonyPosition>(4);
            var rightGroup = new List<P2ASonyPosition>(4);
            foreach (var pos in collab.SonyPositions)
            {
                if (pos.IsLeftGroup)
                {
                    leftGroup.Add(pos);
                }
                else
                {
                    rightGroup.Add(pos);
                }
            }

            leftGroup.Sort((a, b) => a.GetVerticalOrder(isRemote).CompareTo(b.GetVerticalOrder(isRemote)));
            rightGroup.Sort((a, b) => a.GetVerticalOrder(isRemote).CompareTo(b.GetVerticalOrder(isRemote)));

            int[] players = new int[8];
            for (int i = 0; i < 4; i++)
            {
                players[i * 2] = leftGroup[i].PlayerIndex;
                players[i * 2 + 1] = rightGroup[i].PlayerIndex;
            }
            PublishCommanderPlan(sa, CommanderMechanic.P2ASony, players, PairGroupMarks);
        }

        var swap = collab.StackSwap;
        if (swap == null || swap == P2AStackSwap.NoSwap)
        {
            return;
        }
        if (!_markPlans.TryGetValue(CommanderMechanic.P2ASony, out var sonyPlan))
        {
            return;
        }

        int goLeftIdx = Array.IndexOf(sonyPlan.Players, swap.MoveToLeftPlayer);
        int goRightIdx = Array.IndexOf(sonyPlan.Players, swap.MoveToRightPlayer);
        if (goLeftIdx < 0 || goRightIdx < 0)
        {
            return;
        }

        MarkType goLeftOldMark = sonyPlan.Marks[goLeftIdx];
        MarkType goRightOldMark = sonyPlan.Marks[goRightIdx];
        PublishCommanderPlan(
            sa,
            CommanderMechanic.P2AStackSwap,
            [swap.MoveToRightPlayer, swap.MoveToLeftPlayer],
            [goLeftOldMark, goRightOldMark]);
    }

    private void ResetP4CommanderState(ScriptAccessory sa)
    {
        FinishCommanderMarking(sa, CommanderMechanic.P4BlueScreen);
        _completedMechanics.Remove(CommanderMechanic.P4BlueScreen);
        _markPlans.Remove(CommanderMechanic.P4BlueScreen);
    }

    private void TryMarkP4(ScriptAccessory sa)
    {
        var plan = _top.P4.分摊方案;
        if (plan == null || !plan.NeedsSwap)
        {
            return;
        }
        PublishCommanderPlan(
            sa,
            CommanderMechanic.P4BlueScreen,
            [plan.MoveToLeftPlayer, plan.MoveToRightPlayer],
            [Attack1, Bind1]);
    }

    private PriorityDict GetCommanderPriorityDict(CommanderMechanic mechanic)
    {
        string title = mechanic.ToString();
        if (_pdCommander.Title != title)
        {
            _pdCommander.Init(title);
            if (mechanic == CommanderMechanic.P3BMonitor)
            {
                _pdCommander.AddPriorities(HtdhBasePriorities);
            }
            else
            {
                _pdCommander.AddPriorities(ThdBasePriorities);
            }
        }
        return _pdCommander;
    }

    // P2C、P3B 读取实际状态，P5 读取连线、索尼和世界。各阶段求解不依赖输出开关。
    [ScriptMethod(name: "指挥后台_P2C_P3B_状态记录", eventType: EventTypeEnum.StatusAdd,
        eventCondition: ["StatusID:regex:^(3426|3452|3453)$"], userControl: false)]
    public void Commander_后台_P2C_P3B_状态记录(Event ev, ScriptAccessory sa)
    {
        var mechanic = ev.StatusId == STATUS_P2C_STACK
            ? CommanderMechanic.P2CTransition
            : CommanderMechanic.P3BMonitor;
        ScheduleCommanderSolve(sa, mechanic, 150);
    }

    [ScriptMethod(name: "指挥后台_P5A1_一运近线记录", eventType: EventTypeEnum.Tether,
        eventCondition: ["Id:00C8"], userControl: false)]
    public void Commander_后台_P5A1_一运近线记录(Event ev, ScriptAccessory sa)
    {
        lock (_stateLock)
        {
            if (!IsCurrentMechanic(CommanderMechanic.P5ADelta))
            {
                return;
            }
            int a = sa.GetPlayerIdIndex(ev.SourceId);
            int b = sa.GetPlayerIdIndex(ev.TargetId);
            if (a < 0 || a >= 8 || b < 0 || b >= 8 || a == b)
            {
                return;
            }

            var pd = GetCommanderPriorityDict(CommanderMechanic.P5ADelta);
            if (pd.ActionCount >= 2 || pd[a] >= 10 || pd[b] >= 10)
            {
                return;
            }

            int pairWeight = (Math.Min(a, b) + 1) * 10;
            pd.AddPriority(a, pairWeight);
            pd.AddPriority(b, pairWeight);
            pd.ActionCount++;
            if (pd.ActionCount == 2)
            {
                ScheduleCommanderSolve(sa, CommanderMechanic.P5ADelta, 200);
            }
        }
    }

    [ScriptMethod(name: "指挥后台_P5B1_二运索尼记录", eventType: EventTypeEnum.TargetIcon,
        eventCondition: ["Id:regex:^(01A[0-3]|00F4)$"], userControl: false)]
    public void Commander_后台_P5B1_二运索尼记录(Event ev, ScriptAccessory sa)
    {
        lock (_stateLock)
        {
            if (!IsCurrentMechanic(CommanderMechanic.P5BSigma))
            {
                return;
            }
            var pd = GetCommanderPriorityDict(CommanderMechanic.P5BSigma);
            int idx = sa.GetPlayerIdIndex(ev.TargetId);
            if (idx < 0 || idx >= 8 || pd.ActionCount >= 14)
            {
                return;
            }

            uint id = ev.Id0();
            bool isStackOrMark = id == 0xF4;
            int digit = isStackOrMark ? 2 : 1;
            if (pd[idx].GetDecimalDigit(digit) != 0)
            {
                return;
            }

            int weight = isStackOrMark ? 100 : ((int)id - 0x1A0 + 1) * 10;
            pd.AddPriority(idx, weight);
            pd.ActionCount++;
            if (pd.ActionCount != 14)
            {
                return;
            }

            TrySolveP5BSigmaPlan(sa, pd);
        }
    }

    private void TrySolveP5BSigmaPlan(ScriptAccessory sa, PriorityDict pd)
    {
        // 每对按小队顺序排序。iconGroups[1..4] 对应 0x1A0..0x1A3。
        var iconGroups = new List<int>[5];
        for (int groupIdx = 1; groupIdx <= 4; groupIdx++)
        {
            iconGroups[groupIdx] = new List<int>(2);
        }

        var freePlayers = new List<int>(2);
        foreach (var entry in pd.Entries.Values)
        {
            int groupId = entry.Value.GetDecimalDigit(1);
            if (groupId < 1 || groupId > 4)
            {
                return;
            }
            iconGroups[groupId].Add(entry.Key);
            if (entry.Value < 100)
            {
                freePlayers.Add(entry.Key);
            }
        }

        for (int groupId = 1; groupId <= 4; groupId++)
        {
            if (iconGroups[groupId].Count != 2)
            {
                return;
            }
            iconGroups[groupId].Sort();
        }

        if (freePlayers.Count != 2)
        {
            return;
        }
        freePlayers.Sort();

        int freeGroup0 = pd[freePlayers[0]] / 10;
        int freeGroup1 = pd[freePlayers[1]] / 10;
        if (freeGroup0 == freeGroup1)
        {
            return;
        }

        int partnerOfFree0 = iconGroups[freeGroup0][0] == freePlayers[0]
            ? iconGroups[freeGroup0][1]
            : iconGroups[freeGroup0][0];
        int partnerOfFree1 = iconGroups[freeGroup1][0] == freePlayers[1]
            ? iconGroups[freeGroup1][1]
            : iconGroups[freeGroup1][0];

        var bothMarkedGroups = new List<List<int>>(2);
        for (int groupId = 1; groupId <= 4; groupId++)
        {
            if (groupId == freeGroup0 || groupId == freeGroup1)
            {
                continue;
            }
            bothMarkedGroups.Add(iconGroups[groupId]);
        }

        if (bothMarkedGroups.Count != 2)
        {
            return;
        }
        bothMarkedGroups.Sort((a, b) => a[0].CompareTo(b[0]));

        // 未点名者的搭档分别拿圆圈、攻4。
        int[] players =
        [
            freePlayers[0],
            bothMarkedGroups[0][0],
            bothMarkedGroups[1][0],
            partnerOfFree1,
            freePlayers[1],
            bothMarkedGroups[1][1],
            bothMarkedGroups[0][1],
            partnerOfFree0
        ];
        PublishCommanderPlan(sa, CommanderMechanic.P5BSigma, players, SigmaMarks);
    }

    [ScriptMethod(name: "指挥后台_P5B2_P5C2_二三传记录", eventType: EventTypeEnum.ActionEffect,
        eventCondition: ["ActionId:regex:^(31492|31493|31607|31608)$"], userControl: false)]
    public void Commander_后台_P5B2_P5C2_二三传记录(Event ev, ScriptAccessory sa)
    {
        if (ev.ActionId == 31492 || ev.ActionId == 31493)
        {
            ScheduleCommanderSolve(sa, CommanderMechanic.P5BPass2, 0);
        }
        else
        {
            ScheduleCommanderSolve(sa, CommanderMechanic.P5CPass3, 2000);
        }
    }

    [ScriptMethod(name: "指挥后台_P5C3_四传记录", eventType: EventTypeEnum.StartCasting,
        eventCondition: ["ActionId:32374"], userControl: false)]
    public void Commander_后台_P5C3_四传记录(Event ev, ScriptAccessory sa)
    {
        ScheduleCommanderSolve(sa, CommanderMechanic.P5CPass4, 0);
    }

    private async void ScheduleCommanderSolve(ScriptAccessory sa, CommanderMechanic mechanic, int delayMs)
    {
        int runId = _runId;
        lock (_stateLock)
        {
            if (!IsCurrentMechanic(mechanic) || !_triggeredSolvers.Add(mechanic))
            {
                return;
            }
        }

        try
        {
            if (delayMs > 0)
            {
                await Task.Delay(delayMs);
            }

            lock (_stateLock)
            {
                if (runId != _runId || !IsCurrentMechanic(mechanic) || _completedMechanics.Contains(mechanic))
                {
                    return;
                }
                if (sa.Data.PartyList.Count != 8)
                {
                    return;
                }
                if (mechanic == CommanderMechanic.P5CPass3 && _top.当前阶段 != 5.35)
                {
                    return;
                }

                var pd = GetCommanderPriorityDict(mechanic);
                bool solved;
                switch (mechanic)
                {
                    case CommanderMechanic.P2CTransition:
                        solved = TrySolveP2CTransitionPlan(sa, pd);
                        break;
                    case CommanderMechanic.P3BMonitor:
                        solved = TrySolveP3BMonitorPlan(sa, pd);
                        break;
                    case CommanderMechanic.P5ADelta:
                        solved = TrySolveP5ADeltaPlan(sa, pd);
                        break;
                    default:
                        solved = TrySolveP5WorldPassPlan(sa, pd, mechanic);
                        break;
                }

                if (!solved)
                {
                    sa.DebugMsg($"[指挥] {mechanic} 状态不完整，跳过本轮");
                }
            }
        }
        catch (Exception ex)
        {
            sa.Log.Error($"[指挥] {mechanic} 求解失败：{ex.Message}");
        }
    }

    private bool TrySolveP2CTransitionPlan(ScriptAccessory sa, PriorityDict pd)
    {
        int spreadCount = 0;
        int stackCount = 0;
        for (int i = 0; i < 8; i++)
        {
            var player = GetPartyBattleChara(sa, i);
            if (player == null)
            {
                return false;
            }

            if (player.HasStatus(STATUS_P2C_SPREAD))
            {
                pd.AddPriority(i, 10);
                spreadCount++;
            }
            else if (player.HasStatus(STATUS_P2C_STACK))
            {
                pd.AddPriority(i, 100);
                stackCount++;
            }
            else
            {
                pd.AddPriority(i, 200);
            }
        }

        if (spreadCount != 4 || stackCount != 2)
        {
            return false;
        }
        PublishCommanderPlan(sa, CommanderMechanic.P2CTransition, pd.RankedKeys(), StandardEightMarks);
        return true;
    }

    private bool TrySolveP3BMonitorPlan(ScriptAccessory sa, PriorityDict pd)
    {
        int monitorCount = 0;
        for (int i = 0; i < 8; i++)
        {
            var player = GetPartyBattleChara(sa, i);
            if (player == null)
            {
                return false;
            }

            if (player.HasStatusAny([STATUS_MONITOR_RIGHT, STATUS_MONITOR_LEFT]))
            {
                pd.AddPriority(i, 100);
                monitorCount++;
            }
        }

        if (monitorCount != 3)
        {
            return false;
        }
        PublishCommanderPlan(sa, CommanderMechanic.P3BMonitor, pd.RankedKeys(), MonitorMarks);
        return true;
    }

    private bool TrySolveP5ADeltaPlan(ScriptAccessory sa, PriorityDict pd)
    {
        int farCount = 0;
        int nearCount = 0;
        for (int i = 0; i < 8; i++)
        {
            var player = GetPartyBattleChara(sa, i);
            if (player == null)
            {
                return false;
            }

            bool isFar = player.HasStatus(STATUS_DISTANT_WORLD);
            bool isNear = player.HasStatus(STATUS_NEAR_WORLD);
            if (isFar && isNear)
            {
                return false;
            }

            if (isFar || isNear)
            {
                if (pd[i] >= 10)
                {
                    return false;
                }
                if (isFar)
                {
                    farCount++;
                    pd[i] = 100 + i;
                }
                else
                {
                    nearCount++;
                    pd[i] = 200 + i;
                }
            }
            else if (pd[i] < 10)
            {
                pd.AddPriority(i, 300);
            }
        }

        if (farCount != 1 || nearCount != 1)
        {
            return false;
        }

        int[] ranked = pd.RankedKeys();
        int[] players = new int[6];
        MarkType[] marks = new MarkType[6];
        Array.Copy(ranked, players, 6);
        Array.Copy(StandardEightMarks, marks, 6);
        PublishCommanderPlan(sa, CommanderMechanic.P5ADelta, players, marks);
        return true;
    }

    private bool TrySolveP5WorldPassPlan(
        ScriptAccessory sa,
        PriorityDict pd,
        CommanderMechanic mechanic)
    {
        int farCount = 0;
        int nearCount = 0;
        for (int i = 0; i < 8; i++)
        {
            var player = GetPartyBattleChara(sa, i);
            if (player == null)
            {
                return false;
            }

            bool isActive = true;
            if (mechanic == CommanderMechanic.P5CPass3)
            {
                isActive = player.HasStatus(STATUS_FIRST_IN_LINE);
            }
            else if (mechanic == CommanderMechanic.P5CPass4)
            {
                isActive = player.HasStatus(STATUS_SECOND_IN_LINE);
            }

            bool isFar = isActive && player.HasStatus(STATUS_DISTANT_WORLD);
            bool isNear = isActive && player.HasStatus(STATUS_NEAR_WORLD);
            if (isFar && isNear)
            {
                return false;
            }

            if (isFar)
            {
                farCount++;
                pd[i] = 100 + i;
            }
            else if (isNear)
            {
                nearCount++;
                pd[i] = 200 + i;
            }
            else
            {
                int secondInLineBonus = 0;
                if (mechanic == CommanderMechanic.P5CPass3 && player.HasStatus(STATUS_SECOND_IN_LINE))
                {
                    secondInLineBonus = 10;
                }
                int dynamisStacks = sa.GetStatusStackCount(player, STATUS_DYNAMIS);
                // 同潜能量时依赖 PriorityDict 按 Key 升序打破同分，这里不能再加 i。
                pd[i] = 1000 + dynamisStacks * 100 + secondInLineBonus;
            }
        }

        if (farCount != 1 || nearCount != 1)
        {
            return false;
        }

        // 潜能量、二麻只用于选停传。禁标和攻标各自按小队顺序编号。
        var idleEntries = pd.SelectHighestEntries(2);
        foreach (var entry in pd.Entries.Values)
        {
            if (entry.Value >= 1000)
            {
                bool isIdle = idleEntries.Contains(entry);
                entry.Value = (isIdle ? 300 : 0) + entry.Key;
            }
        }

        PublishCommanderPlan(sa, mechanic, pd.RankedKeys(), StandardEightMarks);
        return true;
    }

    // 保留按机制开关的名称。分P、收集、结算和清标不依赖这些开关。

    [ScriptMethod(name: "———————— 《指挥》 ————————", eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"], userControl: true)]
    public void 指挥模式分割线(Event ev, ScriptAccessory sa) { }

    [ScriptMethod(name: "指挥_P1A_线塔初始标点", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(3004|3005|3006|3451)$"], userControl: true, suppress: 10000)]
    public void Commander_P1A_线塔初始标点(Event ev, ScriptAccessory sa)
    {
        if (ev.SourceId != 0)
        {
            RequestCommanderMark(sa, CommanderMechanic.P1ATowerTether);
        }
    }

    [ScriptMethod(name: "指挥_P1B_全能之主标点", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(3004|3005|3006|3451)$"], userControl: true, suppress: 10000)]
    public void Commander_P1B_全能之主标点(Event ev, ScriptAccessory sa)
    {
        if (ev.SourceId != 0)
        {
            RequestCommanderMark(sa, CommanderMechanic.P1BPantokrator);
        }
    }

    [ScriptMethod(name: "指挥_P2A_协作程序索尼标点", eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:regex:^(01A[0123])$"], userControl: true)]
    public void Commander_P2A_协作程序索尼标点(Event ev, ScriptAccessory sa)
    {
        RequestCommanderMark(sa, CommanderMechanic.P2ASony);
    }

    [ScriptMethod(name: "指挥_P2A_眼睛出现分摊标点", eventType: EventTypeEnum.EnvControl,
        eventCondition: ["Id:regex:^0002[0-9A-Fa-f]{4}$"], userControl: true)]
    public void Commander_P2A_眼睛出现分摊标点(Event ev, ScriptAccessory sa)
    {
        if (!IsCurrentMechanic(CommanderMechanic.P2AStackSwap) || !ev.TryGetEyeRegion(out _))
        {
            return;
        }
        RequestCommanderMark(sa, CommanderMechanic.P2AStackSwap);
    }

    [ScriptMethod(name: "指挥_P2A_眼睛激光后分摊标点", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31521"], userControl: true, suppress: 5000)]
    public void Commander_P2A_眼睛激光后分摊标点(Event ev, ScriptAccessory sa)
    {
        RequestCommanderMark(sa, CommanderMechanic.P2AStackSwap);
    }

    [ScriptMethod(name: "指挥_P2C_转场标点", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:3426"], userControl: true, suppress: 10000)]
    public void Commander_P2C_转场标点(Event ev, ScriptAccessory sa)
    {
        RequestCommanderMark(sa, CommanderMechanic.P2CTransition);
    }

    [ScriptMethod(name: "指挥_P3B_小电视标点", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(345[23])$"], userControl: true, suppress: 10000)]
    public void Commander_P3B_小电视标点(Event ev, ScriptAccessory sa)
    {
        RequestCommanderMark(sa, CommanderMechanic.P3BMonitor);
    }

    [ScriptMethod(name: "指挥_P4_分摊换位标点", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:22393"], userControl: true)]
    public void Commander_P4_分摊换位标点(Event ev, ScriptAccessory sa)
    {
        RequestCommanderMark(sa, CommanderMechanic.P4BlueScreen);
    }

    [ScriptMethod(name: "指挥_P5A1_一运标点", eventType: EventTypeEnum.Tether, eventCondition: ["Id:00C8"], userControl: true)]
    public void Commander_P5A1_一运标点(Event ev, ScriptAccessory sa)
    {
        RequestCommanderMark(sa, CommanderMechanic.P5ADelta);
    }

    [ScriptMethod(name: "指挥_P5B1_二运索尼标点", eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:regex:^(01A[0-3]|00F4)$"], userControl: true)]
    public void Commander_P5B1_二运索尼标点(Event ev, ScriptAccessory sa)
    {
        RequestCommanderMark(sa, CommanderMechanic.P5BSigma);
    }

    [ScriptMethod(name: "指挥_P5B2_二传标点", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(31492|31493)$"], userControl: true, suppress: 10000)]
    public void Commander_P5B2_二传标点(Event ev, ScriptAccessory sa)
    {
        RequestCommanderMark(sa, CommanderMechanic.P5BPass2);
    }

    [ScriptMethod(name: "指挥_P5C2_三传标点", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3160[78])$"], userControl: true, suppress: 10000)]
    public void Commander_P5C2_三传标点(Event ev, ScriptAccessory sa)
    {
        RequestCommanderMark(sa, CommanderMechanic.P5CPass3);
    }

    [ScriptMethod(name: "指挥_P5C3_四传标点", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:32374"], userControl: true, suppress: 10000)]
    public void Commander_P5C3_四传标点(Event ev, ScriptAccessory sa)
    {
        RequestCommanderMark(sa, CommanderMechanic.P5CPass4);
    }

    [ScriptMethod(name: "指挥_P1A_线塔轮次切换与清标", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3149[67])$"], userControl: false, suppress: 2000)]
    public void Commander_P1A_线塔轮次切换与清标(Event ev, ScriptAccessory sa)
    {
        lock (_stateLock)
        {
            if (!IsCurrentMechanic(CommanderMechanic.P1ATowerTether)
                || _p1ATowerMarkRound < 1
                || _p1ATowerMarkRound > 4)
            {
                return;
            }
            if (_p1ATowerMarkRound == 4)
            {
                _p1ATowerMarkRound++;
                FinishCommanderMarking(sa, CommanderMechanic.P1ATowerTether);
                return;
            }
            _markPlans.Remove(CommanderMechanic.P1ATowerTether);
            _completedMechanics.Remove(CommanderMechanic.P1ATowerTether);
            if (_activeMarkMechanic == CommanderMechanic.P1ATowerTether && CommanderMode)
            {
                _markRequests.Add(CommanderMechanic.P1ATowerTether);
            }
            PublishP1ATowerRoundPlan(sa, _p1ATowerMarkRound + 1);
        }
    }

    // 只结束匹配的机制。重复结算或兜底事件不重复清标。
    [ScriptMethod(name: "指挥_P1B_全能之主结束清标", eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0017"], userControl: false)]
    public void Commander_P1B_全能之主结束清标(Event ev, ScriptAccessory sa)
    {
        FinishCommanderMarking(sa, CommanderMechanic.P1BPantokrator);
    }

    [ScriptMethod(name: "指挥_P2C_转场结束清标", eventType: EventTypeEnum.Targetable, eventCondition: ["DataId:15717"], userControl: false)]
    public void Commander_P2C_转场结束清标(Event ev, ScriptAccessory sa)
    {
        FinishCommanderMarking(sa, CommanderMechanic.P2CTransition);
    }

    [ScriptMethod(name: "指挥_阶段切换清标", eventType: EventTypeEnum.StartCasting,
        eventCondition: ["ActionId:regex:^(31499|31552|31544|31573|32788|32789|31649)$"], userControl: false)]
    public void Commander_阶段切换清标(Event ev, ScriptAccessory sa)
    {
        switch (ev.ActionId)
        {
            case 31499:
                FinishCommanderMarking(sa, CommanderMechanic.P1ATowerTether);
                break;
            case 31552:
                FinishCommanderMarking(sa, CommanderMechanic.P1BPantokrator);
                break;
            case 31544:
                FinishCommanderMarking(sa, CommanderMechanic.P2ASony);
                break;
            case 31573:
                FinishCommanderMarking(sa, CommanderMechanic.P2CTransition);
                break;
            case 32788:
                FinishCommanderMarking(sa, CommanderMechanic.P5ADelta);
                break;
            case 32789:
                FinishCommanderMarking(sa, CommanderMechanic.P5BPass2);
                break;
            case 31649:
                FinishCommanderMarking(sa, CommanderMechanic.P5CPass4);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(ev));
        }
    }

    [ScriptMethod(name: "指挥_机制结算清标", eventType: EventTypeEnum.ActionEffect,
        eventCondition: ["ActionId:regex:^(31526|31559|31621|31636|31637|31603|31625|33040|31638|31639|32374)$"], userControl: false)]
    public void Commander_机制结算清标(Event ev, ScriptAccessory sa)
    {
        switch (ev.ActionId)
        {
            case 31526:
                if (_top.当前阶段 == 2.15)
                {
                    FinishCommanderMarking(sa, CommanderMechanic.P2ASony);
                }
                break;
            case 31559:
                FinishCommanderMarking(sa, CommanderMechanic.P3BMonitor);
                break;
            case 31621:
                FinishCommanderMarking(sa, CommanderMechanic.P4BlueScreen);
                break;
            case 31636:
            case 31637:
                FinishCommanderMarking(sa, CommanderMechanic.P5ADelta);
                break;
            case 31603:
                FinishCommanderMarking(sa, CommanderMechanic.P5BSigma);
                break;
            case 31625:
            case 33040:
                FinishCommanderMarking(sa, CommanderMechanic.P5BPass2);
                break;
            case 31638:
            case 31639:
                FinishCommanderMarking(sa, CommanderMechanic.P5CPass3);
                break;
            case 32374:
                FinishCommanderMarking(sa, CommanderMechanic.P5CPass4);
                break;
        }
    }

    [ScriptMethod(name: "指挥_P3B_小电视结束清标", eventType: EventTypeEnum.ActionEffect,
        eventCondition: ["ActionId:regex:^(3159[56])$"], userControl: false, suppress: 5000)]
    public async void Commander_P3B_小电视结束清标(Event ev, ScriptAccessory sa)
    {
        int runId = _runId;
        await Task.Delay(1000);
        lock (_stateLock)
        {
            if (runId == _runId)
            {
                FinishCommanderMarking(sa, CommanderMechanic.P3BMonitor);
            }
        }
    }
}
