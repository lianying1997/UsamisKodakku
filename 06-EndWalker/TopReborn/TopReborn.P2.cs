using System;
using KodakkuAssist.Module.GameEvent;
using KodakkuAssist.Script;
using KodakkuAssist.Module.GameEvent.Struct;
using KodakkuAssist.Module.Draw;
using KodakkuAssist.Data;
using KodakkuAssist.Module.Draw.Manager;
using KodakkuAssist.Module.GameOperate;
using KodakkuAssist.Module.GameEvent.Types;
using KodakkuAssist.Extensions;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Numerics;
using Newtonsoft.Json;
using System.Linq;
using System.ComponentModel;
using Dalamud.Utility.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using Lumina.Excel.Sheets;

namespace UsamisKodakku.Scripts._06_EndWalker.TopReborn;

public partial class TopReborn
{
    private partial class RuntimeParams
    {
        public readonly P2StateParams P2 = new();
    }

    #region P2 欧米茄防火墙设置

    [ScriptMethod(name: "———————— 《P2 欧米茄防火墙设置》 ————————", eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P2_欧米茄防火墙设置_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P2A_防火墙_分P", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31552"], userControl: Debugging)]
    public void P2A_防火墙_分P(Event ev, ScriptAccessory sa)
    {
        _top.当前阶段 = 2;
        sa.Method.RemoveDraw($"P1.*");
        _top.P1.Reset(sa);
    }

    [ScriptMethod(name: "P2A_防火墙_BossId记录", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(3155[23])$"], userControl: Debugging)]
    public void P2A_防火墙_BossId记录(Event ev, ScriptAccessory sa)
    {
        const uint FIREWALL_MALE = 31552;
        const uint FIREWALL_FEMALE = 31553;

        switch (ev.ActionId)
        {
            case FIREWALL_FEMALE:
                _top.P2.BossIdFemale = ev.SourceId;
                break;
            case FIREWALL_MALE:
                _top.P2.BossIdMale = ev.SourceId;
                break;
            default:
                return;
        }
    }

    [ScriptMethod(name: "*P2A_防火墙_屏蔽无效目标", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31552"], userControl: true)]
    public void P2A_防火墙_屏蔽无效目标(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2) return;

        if (!SpecialMode) return;
        _top.P2.使能防火墙 = true;
        _top.P2.判断防火墙目标Framework = sa.Method.RegistFrameworkUpdateAction(Action);
        const uint MALE_DISABLE = 3499;
        const uint FEMALE_DISABLE = 3500;
        return;

        void Action()
        {
            var myObject = sa.Data.MyObject;
            if (myObject is null) return;

            if (!_top.P2.使能防火墙)
            {
                if (_top.P2.上一次防火墙状态 == 0) return;
                // P2一运期间
                sa.SetTargetable(sa.GetById(_top.P2.BossIdMale), false);
                sa.SetTargetable(sa.GetById(_top.P2.BossIdFemale), false);
                _top.P2.上一次防火墙状态 = 0;
                return;
            }

            const int MALE_UNTARGETABLE = 1;
            const int FEMALE_UNTARGETABLE = 2;
            const int FREELY_TARGETABLE = 3;
            const int UNREACHABLE = 4;

            int currentState = (myObject.HasStatus(MALE_DISABLE), myObject.HasStatus(FEMALE_DISABLE)) switch
            {
                (true, false) => MALE_UNTARGETABLE,
                (false, true) => FEMALE_UNTARGETABLE,
                (false, false) => FREELY_TARGETABLE,
                _ => UNREACHABLE
            };

            if (currentState == _top.P2.上一次防火墙状态 && _top.P2.上一次防火墙状态 != 0) return;

            _top.P2.上一次防火墙状态 = currentState;
            sa.SetTargetable(sa.GetById(_top.P2.BossIdMale), !myObject.HasStatus(MALE_DISABLE));
            sa.SetTargetable(sa.GetById(_top.P2.BossIdFemale), !myObject.HasStatus(FEMALE_DISABLE));
        }
    }

    [ScriptMethod(name: "P2A_防火墙_一运期间暂时关闭", eventType: EventTypeEnum.Targetable,
        eventCondition: ["Targetable:False", "DataId:regex:^(1571[23])$"], userControl: Debugging, suppress: 1000)]
    public void P2A_防火墙_一运期间暂时关闭(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.1) return;
        sa.DebugMsg($"P2A_防火墙_一运期间暂时关闭");
        _top.P2.使能防火墙 = false;
    }

    [ScriptMethod(name: "P2A_防火墙_男女人性别交换", eventType: EventTypeEnum.ActionEffect,
        eventCondition: ["ActionId:regex:^(3151[78])$"], userControl: Debugging, suppress: 1000)]
    public void P2A_防火墙_男女人性别交换(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.1) return;
        sa.DebugMsg($"P2A_防火墙_男女人性别交换");
        (_top.P2.BossIdFemale, _top.P2.BossIdMale) = (_top.P2.BossIdMale, _top.P2.BossIdFemale);
    }

    [ScriptMethod(name: "*P2A_防火墙_一运后再次开启", eventType: EventTypeEnum.Targetable,
        eventCondition: ["Targetable:True", "DataId:regex:^(1571[23])$"], userControl: Debugging)]
    public void P2A_防火墙_一运后再次开启(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.15) return;
        if (!SpecialMode) return;
        lock (_top.P2)
        {
            if (!_top.P2.可选目标.Add(ev.DataId()) || _top.P2.可选目标.Count != 2) return;
            sa.DebugMsg($"P2A_防火墙_一运后再次开启");
            _top.P2.使能防火墙 = true;
        }
    }

    [ScriptMethod(name: "P2A_防火墙_二运前关闭防火墙判断", eventType: EventTypeEnum.StatusRemove,
        eventCondition: ["StatusID:regex:^(3500|3499)$"], userControl: Debugging, suppress: 1000)]
    public void P2A_防火墙_二运前关闭防火墙判断(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.2) return;
        sa.Method.UnregistFrameworkUpdateAction(_top.P2.判断防火墙目标Framework);
        _top.P2.使能防火墙 = false;
        sa.SetTargetable(sa.GetById(_top.P2.BossIdMale), true);
        sa.SetTargetable(sa.GetById(_top.P2.BossIdFemale), true);
    }

    [ScriptMethod(name: "*P2A_防火墙_无敌设置不可选中", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(671)$"], userControl: true)]
    public void P2_防火墙_无敌设置不可选中(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.2) return;
        if (!SpecialMode) return;
        sa.SetTargetable(sa.GetById(ev.TargetId), false);
    }

    [ScriptMethod(name: "P2A_防火墙_无敌移除", eventType: EventTypeEnum.StatusRemove, eventCondition: ["StatusID:regex:^(671)$"], userControl: Debugging)]
    public void P2_防火墙_无敌移除(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.2) return;
        sa.SetTargetable(sa.GetById(ev.TargetId), true);
    }

    #endregion P2 欧米茄防火墙设置

    #region P2A 协作程序

    [ScriptMethod(name: "———————— 《P2A 协作程序》 ————————", eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P2A_协作程序_分割线(Event ev, ScriptAccessory sa)
    {
    }

    // PriorityDict 只描述初始站位。分摊期间不再修改优先值，保留原标和搭档关系。
    private sealed record P2ASonyPosition(int PlayerIndex, int PriorityValue)
    {
        public int IconOrder => PriorityValue.GetDecimalDigit(1);
        public bool IsLeftGroup => PriorityValue < 100;

        public int GetVerticalOrder(bool isRemote)
        {
            return isRemote && !IsLeftGroup ? -IconOrder : IconOrder;
        }
    }

    private sealed record P2AStackSwap(int MoveToLeftPlayer, int MoveToRightPlayer)
    {
        public static readonly P2AStackSwap NoSwap = new(-1, -1);

        public bool IsLeftGroupAfterSwap(P2ASonyPosition origin)
        {
            return origin.PlayerIndex == MoveToLeftPlayer
                || (origin.IsLeftGroup && origin.PlayerIndex != MoveToRightPlayer);
        }
    }

    private sealed class P2ACollabState
    {
        public bool? IsRemote;
        public P2ASonyPosition[] SonyPositions = [];
        public readonly HashSet<int> StackTargets = [];
        public P2AStackSwap? StackSwap;

        public void RecordSony(PriorityDict pd, int playerIndex, int iconPriority)
        {
            if (playerIndex < 0 || playerIndex >= 8 || iconPriority == 0 || pd[playerIndex] >= 10)
            {
                return;
            }

            pd.AddPriority(playerIndex, iconPriority);
            pd.AddActionCount();
            if (pd.ActionCount != 8)
            {
                return;
            }

            // 同图形按职能优先级分左右，右组 +100。先完成分组，再更改优先值。
            var sortedBefore = pd.SelectLowestEntries(8);
            var rightGroupPlayers = new int[4];
            for (int i = 0; i < 4; i++)
            {
                var first = sortedBefore[i * 2];
                var second = sortedBefore[i * 2 + 1];
                int iconOrder = first.Value.GetDecimalDigit(1);
                if (iconOrder < 1 || iconOrder > 4 || second.Value.GetDecimalDigit(1) != iconOrder)
                {
                    return;
                }
                if (i > 0 && sortedBefore[(i - 1) * 2].Value.GetDecimalDigit(1) == iconOrder)
                {
                    return;
                }
                rightGroupPlayers[i] = second.Key;
            }

            foreach (int rightPlayer in rightGroupPlayers)
            {
                pd.AddPriority(rightPlayer, 100);
            }

            var sortedAfter = pd.SelectLowestEntries(8);
            var positions = new P2ASonyPosition[8];
            for (int i = 0; i < 8; i++)
            {
                positions[i] = new P2ASonyPosition(sortedAfter[i].Key, sortedAfter[i].Value);
            }
            SonyPositions = positions;
        }

        public void TrySolveStackSwap()
        {
            if (StackSwap != null || !IsRemote.HasValue || SonyPositions.Length != 8 || StackTargets.Count != 2)
            {
                return;
            }

            P2ASonyPosition? target0 = null;
            P2ASonyPosition? target1 = null;
            foreach (var pos in SonyPositions)
            {
                if (!StackTargets.Contains(pos.PlayerIndex))
                {
                    continue;
                }
                if (target0 == null)
                {
                    target0 = pos;
                }
                else
                {
                    target1 = pos;
                    break;
                }
            }

            if (target0 == null || target1 == null)
            {
                return;
            }

            if (target0.IsLeftGroup != target1.IsLeftGroup)
            {
                StackSwap = P2AStackSwap.NoSwap;
                return;
            }

            bool isRemote = IsRemote.Value;
            var lowerTarget = target0.GetVerticalOrder(isRemote) >= target1.GetVerticalOrder(isRemote)
                ? target0
                : target1;

            P2ASonyPosition? partner = null;
            foreach (var pos in SonyPositions)
            {
                if (pos.IconOrder == lowerTarget.IconOrder && pos.PlayerIndex != lowerTarget.PlayerIndex)
                {
                    partner = pos;
                    break;
                }
            }
            if (partner == null)
            {
                return;
            }

            if (lowerTarget.IsLeftGroup)
            {
                StackSwap = new P2AStackSwap(partner.PlayerIndex, lowerTarget.PlayerIndex);
            }
            else
            {
                StackSwap = new P2AStackSwap(lowerTarget.PlayerIndex, partner.PlayerIndex);
            }
        }
    }

    [ScriptMethod(name: "P2A_协作程序_分P", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31550"], userControl: Debugging)]
    public void P2A_协作程序_分P(Event ev, ScriptAccessory sa)
    {
        lock (_stateLock)
        {
            _top.当前阶段 = 2.1;
            _top.P2.协作 = new P2ACollabState();
            _pd.Init("P2索尼");
            _pd.AddPriorities(HtdhBasePriorities);
        }
    }

    [ScriptMethod(name: "P2A_协作程序_远近记录", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(3427|3428)$"], userControl: Debugging, suppress: 10000)]
    public void P2_协作程序_远近记录(Event ev, ScriptAccessory sa)
    {
        lock (_stateLock)
        {
            if (_top.当前阶段 != 2.1) return;
            _top.P2.协作.IsRemote ??= ev.StatusId == 3428;
            UpdateP2ACollabState(sa);
        }
    }

    [ScriptMethod(name: "P2A_协作程序_索尼记录", eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:regex:^(01A[0123])$"], userControl: Debugging)]
    public async void P2_协作程序_索尼记录(Event ev, ScriptAccessory sa)
    {
        const uint CIRCLE_1 = 416;
        const uint CROSS_2 = 419;
        const uint TRIANGLE_3 = 417;
        const uint SQUARE_4 = 418;

        P2ACollabState collab;
        lock (_stateLock)
        {
            if (_top.当前阶段 != 2.1) return;
            collab = _top.P2.协作;
            if (collab.SonyPositions.Length != 0) return;

            int iconPriority = ev.Id0() switch
            {
                CIRCLE_1 => 10,   // 圆
                CROSS_2 => 20,    // 叉
                TRIANGLE_3 => 30, // 三角
                SQUARE_4 => 40,   // 方块
                _ => 0
            };
            collab.RecordSony(_pd, sa.GetPlayerIdIndex((uint)ev.TargetId), iconPriority);
            if (collab.SonyPositions.Length != 8) return;
            sa.DebugMsg(_pd.ShowPriorities());
            if (collab.IsRemote.HasValue)
            {
                UpdateP2ACollabState(sa);
                return;
            }
        }

        // 仅在远近事件缺失时查队员状态。沿用原先等待 1 秒后按近线处理的兜底。
        for (int attempt = 0; attempt < 20; attempt++)
        {
            bool? remote = null;
            for (int i = 0; i < sa.Data.PartyList.Count && remote == null; i++)
            {
                var chara = GetPartyBattleChara(sa, i);
                if (chara == null) continue;
                if (chara.HasStatus(3428)) remote = true;
                else if (chara.HasStatus(3427)) remote = false;
            }
            lock (_stateLock)
            {
                if (_top.P2.协作 != collab || _top.当前阶段 != 2.1 || collab.IsRemote.HasValue) return;
                if (remote.HasValue)
                {
                    collab.IsRemote = remote;
                    UpdateP2ACollabState(sa);
                    return;
                }
            }
            await Task.Delay(50);
        }
        lock (_stateLock)
        {
            if (_top.P2.协作 != collab || _top.当前阶段 != 2.1 || collab.IsRemote.HasValue) return;
            sa.DebugMsg("P2A 未检测到远近状态，按近线处理");
            collab.IsRemote = false;
            UpdateP2ACollabState(sa);
        }
    }

    // 在 _stateLock 内调用。索尼、远近、分摊三种事件可以任意顺序到达。
    private void UpdateP2ACollabState(ScriptAccessory sa)
    {
        var collab = _top.P2.协作;
        collab.TrySolveStackSwap();
        if (collab.StackSwap != null)
        {
            _top.当前阶段 = 2.15;
            if (collab.StackSwap == P2AStackSwap.NoSwap)
            {
                sa.DebugMsg("分摊无需换位");
            }
            else
            {
                sa.DebugMsg($"分摊换位：{Role[collab.StackSwap.MoveToLeftPlayer]} 去左，{Role[collab.StackSwap.MoveToRightPlayer]} 去右");
            }
        }
        TryMarkP2A(sa);
    }

    [ScriptMethod(name: "P2A_协作程序_男女人攻击范围", eventType: EventTypeEnum.PlayActionTimeline, eventCondition: ["Id:7747", "SourceDataId:regex:^(1571[45])$"])]
    public void P2_协作程序_男女人攻击范围(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.1) return;
        Vector3 pos = ev.SourcePosition;
        if (Vector3.Distance(pos, Center) > 12) return;

        var obj = sa.GetById(ev.SourceId);
        if (obj == null) return;

        var dataId = obj.DataId;
        var transId = sa.GetTransformationId(obj);
        if (transId == null) return;

        const uint MAN = 15714, WOMAN = 15715;
        // const byte MAN_CHARIOT = 0, MAN_DONUT = 4, WOMAN_CROSS = 0, WOMAN_HOTWING = 4;

        switch (dataId == MAN, transId == 0)
        {
            case (true, true):
                sa.DrawCircle(ev.SourceId, 0, 5500, $"P2_协作程序_男女人攻击范围_男钢铁", 10, sa.Data.DefaultDangerColor);
                break;
            case (true, false):
                sa.DrawDonut(ev.SourceId, 0, 5500, $"P2_协作程序_男女人攻击范围_男月环", 40, 10, sa.Data.DefaultDangerColor);
                break;
            case (false, true):
                var dp1 = sa.DrawRect(ev.SourceId, 0, 5500, $"P2_协作程序_男女人攻击范围_女十字1", 0, 10, 60, sa.Data.DefaultDangerColor, draw: false);
                var dp2 = sa.DrawRect(ev.SourceId, 0, 5500, $"P2_协作程序_男女人攻击范围_女十字2", float.Pi / 2, 10, 60, sa.Data.DefaultDangerColor, draw: false);
                sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Straight, dp1);
                sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Straight, dp2);
                break;
            case (false, false):
                var dp3 = sa.DrawDonut(ev.SourceId, 0, 5500, $"P2_协作程序_男女人攻击范围_女辣翅", 60, 8, sa.Data.DefaultDangerColor, draw: false);
                sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.HotWing, dp3);
                break;
        }
    }

    [ScriptMethod(name: "P2A_协作程序_男女人攻击范围删除", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3152[56])$"], userControl: Debugging, suppress: 10000)]
    public void P2_协作程序_男女人攻击范围删除(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.1) return;
        // 采用男人的钢铁月环释放标记删除
        sa.Method.RemoveDraw($"P2_协作程序_男女人攻击范围.*");
        _top.P2.眼睛激光准备绘图 = true;
    }

    [ScriptMethod(name: "P2A_协作程序_眼睛激光范围", eventType: EventTypeEnum.EnvControl, eventCondition: ["Flag:2"])]
    public async void P2_协作程序_眼睛激光范围(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.1) return;
        if (!await WaitUntilConditions([() => _top.P2.眼睛激光准备绘图], timeoutMs: 10000)) return;
        if (_top.当前阶段 != 2.1) return;
        var basePos = new Vector3(100, 0, 80);
        var eyePos = basePos.RotateAndExtend(Center, -45f.DegToRad() * _top.P2.大眼睛方位);
        sa.DrawRect(eyePos, Center, 0, 10000, "P2_协作程序_眼睛激光", 0, 16, 40, sa.Data.DefaultDangerColor);
        _top.P2.眼睛激光准备绘图 = false;
    }

    [ScriptMethod(name: "P2A_协作程序_眼睛激光与索尼指路删除", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31521"], userControl: Debugging)]
    public void P2_协作程序_眼睛激光与索尼指路删除(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.1) return;
        sa.Method.RemoveDraw($"P2_协作程序_眼睛激光");
        sa.Method.RemoveDraw($"P2_协作程序_索尼站位");
    }

    [ScriptMethod(name: "P2A_协作程序_眼睛激光方位记录", 
        eventType: EventTypeEnum.EnvControl, 
        eventCondition: ["Flag:2"], userControl: Debugging)]
    public void P2_协作程序_眼睛激光方位记录(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.1) return;
        if (!ev.TryGetEyeRegion(out var region)) return;
        sa.DebugMsg($"记录下Flag2，region：{region}");
        // Index从1开始，以A为初始，顺时针增加
        _top.P2.大眼睛方位 = region;
        _top.P2.眼睛激光方位记录 = true;
    }

    [ScriptMethod(name: "P2A_协作程序_索尼站位", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3152[56])$"],
        userControl: true, suppress: 10000)]
    public async void P2_协作程序_索尼站位(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.1) return;
        var p2 = _top.P2;
        if (!await WaitUntilConditions([() => p2.眼睛激光方位记录,
            () => p2.协作.SonyPositions.Length == 8 && p2.协作.IsRemote.HasValue])) return;

        // BasePos的定义均以 圆高-叉高-角高-方高-圆低-...的顺序
        List<Vector3> middleBasePos =
        [
            new(88.5f, 0, 85.5f), new(88.5f, 0, 95.0f), new(88.5f, 0, 105.0f), new(88.5f, 0, 114.5f),
            new(111.5f, 0, 85.5f), new(111.5f, 0, 95.5f), new(111.5f, 0, 105.0f), new(111.5f, 0, 114.5f)
        ];
        List<Vector3> farBasePos =
        [
            new(91.5f, 0, 83.0f), new(82.0f, 0, 93.0f), new(82.0f, 0, 107.0f), new(91.5f, 0, 117.0f),
            new(108.5f, 0, 117.0f), new(118.0f, 0, 107.0f), new(118.0f, 0, 93.0f), new(108.5f, 0, 83.0f)
        ];

        int myIndex = sa.GetMyIndex();
        int rank = -1;
        for (int i = 0; i < p2.协作.SonyPositions.Length; i++)
        {
            if (p2.协作.SonyPositions[i].PlayerIndex == myIndex)
            {
                rank = i;
                break;
            }
        }
        if (rank < 0) return;
        var pos = (p2.协作程序是远线 ? farBasePos : middleBasePos)[rank].RotateAndExtend(Center, p2.大眼睛方位 * -45f.DegToRad());
        sa.DrawGuidance(pos, 0, 10000, $"P2_协作程序_索尼站位", sa.Data.DefaultSafeColor);

        p2.眼睛激光方位记录 = false;
    }

    [ScriptMethod(name: "P2A_协作程序_男人钢铁位置记录", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31516"], userControl: Debugging)]
    public void P2_协作程序_男人钢铁位置记录(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.1) return;
        _top.P2.男人钢铁方位 = ev.SourcePosition.GetRadian(Center).RadianToRegion(8, isDiagDiv: true);
        sa.DebugMsg($"男人钢铁方位 {_top.P2.男人钢铁方位}");
        _top.P2.男人钢铁方位记录 = true;
    }

    [ScriptMethod(name: "P2A_协作程序_分摊记录", eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0064"], userControl: Debugging)]
    public void P2_协作程序_分摊站位(Event ev, ScriptAccessory sa)
    {
        lock (_stateLock)
        {
            if (_top.当前阶段 != 2.1) return;
            int index = sa.GetPlayerIdIndex((uint)ev.TargetId);
            var targets = _top.P2.协作.StackTargets;
            if (index < 0 || index >= 8 || targets.Count >= 2 || !targets.Add(index)) return;
            UpdateP2ACollabState(sa);
        }
    }

    [ScriptMethod(name: "P2A_协作程序_分摊指路", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31521"], userControl: true)]
    public async void P2_协作程序_分摊指路(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.1 && _top.当前阶段 != 2.15) return;
        var p2 = _top.P2;
        var collab = p2.协作;

        if (!await WaitUntilConditions([
            () => collab.StackSwap != null,
            () => p2.男人钢铁方位记录
        ])) return;

        try
        {
            int leftRegion = (p2.男人钢铁方位 + 2 + 8) % 8;
            int rightRegion = (p2.男人钢铁方位 - (p2.协作程序是远线 ? 2 : 4) + 8) % 8;
            sa.DebugMsg($"分摊左方位 {leftRegion}，右方位 {rightRegion}");

            var dp1 = sa.DrawLine(Center, 0, 0, 6000, $"P2_协作程序_指引线左", leftRegion * 45f.DegToRad(), 20f, 20f, sa.Data.DefaultDangerColor,
                draw: false);
            dp1.Color = new Vector4(0.1f, 1f, 0.1f, 1);
            var dp2 = sa.DrawLine(Center, 0, 0, 6000, $"P2_协作程序_指引线右", rightRegion * 45f.DegToRad(), 20f, 20f, sa.Data.DefaultDangerColor,
                draw: false);
            dp2.Color = new Vector4(0.1f, 1f, 0.1f, 1);
            sa.Method.SendDraw(DrawModeEnum.Vfx, DrawTypeEnum.Line, dp1);
            sa.Method.SendDraw(DrawModeEnum.Vfx, DrawTypeEnum.Line, dp2);

            int myIndex = sa.GetMyIndex();
            P2ASonyPosition? origin = null;
            foreach (var item in collab.SonyPositions)
            {
                if (item.PlayerIndex == myIndex)
                {
                    origin = item;
                    break;
                }
            }
            var swap = collab.StackSwap;
            if (origin == null || swap == null) return;
            int safePosRegion = swap.IsLeftGroupAfterSwap(origin) ? leftRegion : rightRegion;
            var pos = new Vector3(100, 0, 105).RotateAndExtend(Center, safePosRegion * 45f.DegToRad());
            sa.DrawGuidance(pos, 0, 10000, $"P2_协作程序_分摊击退位置", sa.Data.DefaultSafeColor);

            if (!await WaitUntilConditions([() => p2.女人击退记录], timeoutMs: 10000)) return;
            if (_top.当前阶段 != 2.1 && _top.当前阶段 != 2.15) return;

            sa.Method.RemoveDraw($"P2_协作程序_分摊击退位置");
            var pos2 = new Vector3(100, 0, p2.协作程序是远线 ? 119.5f : 115f).RotateAndExtend(Center, safePosRegion * 45f.DegToRad());
            sa.DrawGuidance(pos2, 0, 10000, $"P2_协作程序_分摊击退后续", sa.Data.DefaultSafeColor);

            if (!await WaitUntilConditions([() => p2.男人分摊钢铁记录], timeoutMs: 10000)) return;
            if (_top.当前阶段 != 2.1 && _top.当前阶段 != 2.15) return;
            sa.Method.RemoveDraw($"P2_协作程序.*");
        }
        finally
        {
            p2.男人钢铁方位记录 = false;
            p2.女人击退记录 = false;
            p2.男人分摊钢铁记录 = false;
        }
    }

    [ScriptMethod(name: "P2A_协作程序_女人场中击退记录", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31534"],
        userControl: Debugging, suppress: 10000)]
    public void P2_协作程序_女人击退记录(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.15) return;
        _top.P2.女人击退记录 = true;
    }

    [ScriptMethod(name: "P2A_协作程序_男人分摊钢铁记录", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31526"],
        userControl: Debugging, suppress: 10000)]
    public void P2_协作程序_男人分摊钢铁记录(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.15) return;
        _top.P2.男人分摊钢铁记录 = true;
    }

    #endregion P2A 协作程序

    #region P2B 刀光剑舞

    [ScriptMethod(name: "———————— 《P2B 刀光剑舞》 ————————", eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P2B_刀光剑舞_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P2B_刀光剑舞_分P", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31544"], userControl: Debugging)]
    public void P2_刀光剑舞_分P(Event @event, ScriptAccessory accessory)
    {
        _top.当前阶段 = 2.2;
    }

    [ScriptMethod(name: "P2B_刀光剑舞_射手天箭", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31539"], userControl: true)]
    public void P2_刀光剑舞_射手天剑(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.2) return;
        sa.DrawRect(ev.SourceId, 1000, 7000, $"P2_刀光剑舞_射手天剑", 0, 10, 42, sa.Data.DefaultDangerColor);
    }

    [ScriptMethod(name: "P2B_刀光剑舞_射手天箭删除", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31539"], userControl: Debugging)]
    public void P2_刀光剑舞_射手天箭删除(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.2) return;
        sa.Method.RemoveDraw($"P2_刀光剑舞_射手天箭");
    }

    [ScriptMethod(name: "P2B_刀光剑舞_接线顺劈", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(3154[01])$"], userControl: true)]
    public void P2_刀光剑舞_接线顺劈(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.2) return;
        var dp = sa.DrawFan(ev.SourceId, 0, 5500, 2000, $"P2_刀光剑舞_接线顺劈",
            float.Pi / 2, 0, 40, 0, sa.Data.DefaultDangerColor, draw: false);
        dp.TargetResolvePattern = PositionResolvePatternEnum.TetherTarget;
        sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Fan, dp);
    }

    [ScriptMethod(name: "P2B_刀光剑舞_接线顺劈删除", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3154[01])$"], userControl: Debugging, suppress: 10000)]
    public void P2_刀光剑舞_接线顺劈删除(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.2) return;
        sa.Method.RemoveDraw($"P2_刀光剑舞_接线顺劈");
    }

    [ScriptMethod(name: "P2B_刀光剑舞_盾连击指路方向提示", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31527"], userControl: true)]
    public void P2_刀光剑舞_盾连击指路方向提示(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.2) return;
        if (sa.Data.MyObject.IsTank())
        {
            var dp = sa.DrawLine(sa.Data.Me, ev.SourceId, 0, 10000, $"P2_刀光剑舞_盾连击男人连线", 0, 3f, 10f, sa.Data.DefaultSafeColor, byY: true, draw: false);
            dp.Color = new Vector4(0f, 1f, 1f, 1f);
            sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Line, dp);

            var spos = ev.SourcePosition;
            var myPos = new Vector3(100, 0, 108).RotateAndExtend(Center,
                spos.GetRadian(Center) + (sa.GetMyIndex() == 0 ? 20f : -20f).DegToRad());
            sa.DrawGuidance(myPos, 0, 10000, $"P2_刀光剑舞_盾连击指路方向提示", sa.Data.DefaultSafeColor);
        }
        else
            sa.DrawGuidance(Center, 0, 10000, $"P2_刀光剑舞_盾连击指路方向提示", sa.Data.DefaultSafeColor);
    }

    [ScriptMethod(name: "P2B_刀光剑舞_盾连击指路方向删除", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31527"], userControl: Debugging)]
    public void P2_刀光剑舞_盾连击指路方向删除(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.2) return;
        sa.Method.RemoveDraw($"P2_刀光剑舞_盾连击.*");
    }

    [ScriptMethod(name: "P2B_刀光剑舞_盾连击后分摊", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31528", "TargetIndex:1"], userControl: true)]
    public void P2_刀光剑舞_盾连击后分摊(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.2) return;

        var targetIsMe = ev.TargetId == sa.Data.Me;
        var dp = sa.DrawCircle(ev.SourceId, 0, 10000, $"P2_刀光剑舞_分摊", 6f, (!targetIsMe) ? sa.Data.DefaultSafeColor : sa.Data.DefaultDangerColor, draw: false);
        dp.SetDistanceOrder(true, true, 1);
        sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Circle, dp);

        sa.Method.TextInfo(targetIsMe ? "出去出去" : "集合分摊", 3000);
        sa.Method.TTS(targetIsMe ? "出去出去" : "集合分摊");
    }

    [ScriptMethod(name: "P2B_刀光剑舞_盾连击后分摊删除", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31529", "TargetIndex:1"], userControl: Debugging)]
    public void P2_刀光剑舞_盾连击后分摊删除(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.2) return;
        sa.Method.RemoveDraw($"P2_刀光剑舞_分摊");
    }

    #endregion P2B 刀光剑舞

    #region P2C 转场

    [ScriptMethod(name: "P2C_转场_分P", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31507"], userControl: Debugging)]
    public void P2C_转场_分P(Event ev, ScriptAccessory sa)
    {
        _top.当前阶段 = 2.5;
        _pd.Init("P2.5转场");
    }

    [ScriptMethod(name: "P2C_转场_记录头标", eventType: EventTypeEnum.Marker, eventCondition: ["Operate:Add", "Id:regex:^(0[1234679]|10)$"],
        userControl: Debugging)]
    public void P2C_转场_记录头标(Event ev, ScriptAccessory sa)
    {
        // 取攻击1234、锁链12、禁止12
        if (_top.当前阶段 != 2.5) return;

        lock (_pd)
        {
            var idx = sa.GetPlayerIdIndex((uint)ev.TargetId);
            if (!_pd.RecordMarker(idx, ev.Id0(), PriorityDict.MarkerScheme.Standard)) return;
            sa.DebugMsg($"P2C_转场_记录头标：头标记录完毕");
            sa.DebugMsg($"{_pd.ShowPriorities()}");
            _top.P2.转场头标记录 = true;   // 头标记录
        }
    }

    [ScriptMethod(name: "P2C_转场_初始位置指路", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(3426)$"],
        userControl: true, suppress: 10000)]
    public async void P2C_转场_初始位置(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.5) return;
        var runId = _runId;

        // Atk1-4, Bind1-2, Stop1-2
        List<float> deg = [-90f, -30f, 30f, 90f, -150f, 150f, -150f, 150f];
        int myIndex = sa.GetMyIndex();

        await WaitUntilConditions([() => _top.P2.转场头标记录], timeoutMs: 3000);
        if (runId != _runId || _top.当前阶段 != 2.5) return;
        int rank = GetMarkerOrPlanRank(CommanderMechanic.P2CTransition, myIndex);
        if (rank < 0) return;
        float myPosDeg = deg[rank];
        var pos = new Vector3(100, 0, 119.5f).RotateAndExtend(Center, myPosDeg.DegToRad());
        sa.DrawGuidance(pos, 0, 5000, $"P2C_转场_初始位置指路", sa.Data.DefaultSafeColor);
    }

    [ScriptMethod(name: "P2C_转场_地震", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3156[789]|31570)$", "TargetIndex:1"],
        userControl: true)]
    public void P2C_转场_地震(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.5) return;
        const uint CHARIOT = 31567, DONUT_1 = 31568, DONUT_2 = 31569, DONUT_3 = 31570;

        (int outScale, int innerScale, int donutCount) = ev.ActionId switch
        {
            CHARIOT => (12, 6, 1),
            DONUT_1 => (18, 12, 2),
            DONUT_2 => (24, 18, 3),
            _ => (0, 0, 4)
        };

        string prefix = "P2C_转场_地震月环";
        sa.Method.RemoveDraw($"{prefix}{donutCount-1}");
        if (donutCount == 4) return;

        var dp = sa.DrawDonut(Center, 0, 10000, $"{prefix}{donutCount}", outScale, innerScale, sa.Data.DefaultDangerColor, draw: false);
        dp.Color = sa.Data.DefaultDangerColor.WithW(2f);
        sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Donut, dp);

        if (donutCount != 3) return;
        sa.Method.RemoveDraw($"P2C_转场_初始位置指路");
    }

    [ScriptMethod(name: "P2C_转场_手臂位置记录", eventType: EventTypeEnum.PlayActionTimeline,
        eventCondition: ["Id:regex:^(774[78])$", "SourceDataId:regex:^(1571[89])$"], userControl: Debugging, suppress: 10000)]
    public void P2C_转场_手臂位置记录(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.5) return;
        var region = ev.SourcePosition.GetRadian(Center).RadianToRegion(6, isDiagDiv: true);
        _top.P2.转场手臂先正三角 = region % 2 == 1;
    }

    [ScriptMethod(name: "P2C_转场_分摊分散指路", eventType: EventTypeEnum.StartCasting,
        eventCondition: ["ActionId:regex:^(31566)$"], userControl: true, suppress: 10000)]
    public void P2C_转场_分摊分散指路(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.5) return;

        // Atk1-4, Bind1-2, Stop1-2
        List<float> deg = [-90f, -30f, 30f, 90f, -150f, 150f, -150f, 150f];
        int myPriIndex = GetMarkerOrPlanRank(CommanderMechanic.P2CTransition, sa.GetMyIndex());
        if (myPriIndex < 0) return;

        float myPosDeg = deg[myPriIndex];
        Vector3 regionPos = new Vector3(100, 0, 119.5f).RotateAndExtend(Center, myPosDeg.DegToRad());

        List<bool> ccwPrep     = [false, true, false, true, true, false, true, false];
        List<bool> ccwMovement = [true, false, true, false, false, true, false, true];

        const float PREP_ROTATE_DEG_BASE = 7.5f;
        const float MOVEMENT_ROTATE_DEG_BASE = 25f;
        const float MOVEMENT_EXTEND_DISTANCE_BASE = -3f;

        float prepRotateDeg = PREP_ROTATE_DEG_BASE.DegToRad() * (ccwPrep[myPriIndex] ? 1 : -1) * (_top.P2.转场手臂先正三角 ? 1 : -1);
        float movementRotateDeg = MOVEMENT_ROTATE_DEG_BASE.DegToRad() * (ccwMovement[myPriIndex] ? 1 : -1) * (_top.P2.转场手臂先正三角 ? 1 : -1);

        Vector3 prepPos = regionPos.RotateAndExtend(Center, prepRotateDeg);
        Vector3 movementPos = prepPos.RotateAndExtend(Center, movementRotateDeg, MOVEMENT_EXTEND_DISTANCE_BASE);

        sa.DrawGuidance(prepPos, 0, 2000, $"P2C_转场_分摊分散指路1", sa.Data.DefaultSafeColor);
        sa.DrawGuidance(prepPos, movementPos, 0, 2000, $"P2C_转场_分摊分散指路2预备", sa.Data.DefaultDangerColor);
        sa.DrawGuidance(movementPos, 2000, 2000, $"P2C_转场_分摊分散指路2", sa.Data.DefaultSafeColor);
    }

    [ScriptMethod(name: "*P2C_转场_屏蔽场地月环与手臂钢铁释放后特效", eventType: EventTypeEnum.ActionEffect,
        eventCondition: ["ActionId:regex:^(3156[689]|31570)$", "TargetIndex:1"], userControl: true)]
    public void P2C_转场_屏蔽特效(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.5) return;
        if (!SpecialMode) return;
        sa.WriteVisible(sa.GetById((uint)ev.SourceId), false);
    }

    #endregion P2C 转场

    private class P2StateParams
    {
        public ulong BossIdMale = 0;
        public ulong BossIdFemale = 0;

        public int 上一次防火墙状态 = 0;
        public P2ACollabState 协作 = new();
        public bool 协作程序是远线 => 协作.IsRemote == true;
        public readonly HashSet<uint> 可选目标 = [];
        public bool 使能防火墙 = false;
        public bool 转场手臂先正三角 = false;
        public int 大眼睛方位 = 0;
        public int 男人钢铁方位 = 0;

        public volatile bool 眼睛激光方位记录;
        public volatile bool 男人钢铁方位记录;
        public volatile bool 女人击退记录;
        public volatile bool 男人分摊钢铁记录;
        public volatile bool 眼睛激光准备绘图;
        public volatile bool 转场头标记录;

        public string 判断防火墙目标Framework = "";

        public void Reset(ScriptAccessory sa)
        {
            BossIdMale = 0;
            BossIdFemale = 0;

            上一次防火墙状态 = 0;
            协作 = new();
            可选目标.Clear();
            使能防火墙 = false;
            转场手臂先正三角 = false;
            大眼睛方位 = 0;
            男人钢铁方位 = 0;

            sa.Method.UnregistFrameworkUpdateAction(判断防火墙目标Framework);
            判断防火墙目标Framework = "";
        }

    }
}
