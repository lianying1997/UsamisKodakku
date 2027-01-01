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
        public readonly P4StateParams P4 = new();
    }

    // 排序后，前三名未点名者和第一名分摊者去左，其余去右。
    private sealed record P4StackPlan(
        int LeftTargetPlayer,
        int RightTargetPlayer,
        int[] LeftGroupPlayers,
        int MoveToLeftPlayer,
        int MoveToRightPlayer)
    {
        public bool NeedsSwap => MoveToLeftPlayer >= 0;
    }

    private static P4StackPlan? RecordP4StackTarget(PriorityDict pd, int playerIndex)
    {
        if (playerIndex < 0 || playerIndex >= 8 || pd.ActionCount >= 2 || pd[playerIndex] >= 10)
        {
            return null;
        }
        pd.AddPriority(playerIndex, 10);
        pd.AddActionCount();
        if (pd.ActionCount != 2)
        {
            return null;
        }

        var sorted = pd.SelectLowestEntries(8);
        int leftTargetPlayer = sorted[6].Key;
        int rightTargetPlayer = sorted[7].Key;
        int[] leftGroupPlayers =
        [
            sorted[0].Key,
            sorted[1].Key,
            sorted[2].Key,
            leftTargetPlayer
        ];

        // 对照初始半区，直接找出分摊后换边的玩家。基础优先值 1~4 在左，5~8 在右。
        int moveToLeftPlayer = -1;
        foreach (int memberIdx in leftGroupPlayers)
        {
            if (P4BasePriorities[memberIdx] > 4)
            {
                moveToLeftPlayer = memberIdx;
                break;
            }
        }

        int moveToRightPlayer = -1;
        foreach (var entry in sorted)
        {
            int memberIdx = entry.Key;
            if (P4BasePriorities[memberIdx] <= 4 && Array.IndexOf(leftGroupPlayers, memberIdx) < 0)
            {
                moveToRightPlayer = memberIdx;
                break;
            }
        }

        return new P4StackPlan(
            leftTargetPlayer,
            rightTargetPlayer,
            leftGroupPlayers,
            moveToLeftPlayer,
            moveToRightPlayer);
    }

    #region P4 蓝屏

    [ScriptMethod(name: "———————— 《P4 蓝屏》 ————————", eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P4_蓝屏_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P4_蓝屏_分P", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(31559)$"],
        userControl: Debugging)]
    public void P4_蓝屏_分P(Event ev, ScriptAccessory sa)
    {
        _top.当前阶段 = 4;
        _top.P3.Reset(sa);
        _top.P4.BossId = ev.SourceId;
    }

    [ScriptMethod(name: "P4_蓝屏_每轮波动炮初始化", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3161[05])$"], userControl: Debugging, suppress: 1000)]
    public void P4_蓝屏_每轮波动炮初始化(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 4) return;
        sa.Method.RemoveDraw($"P4_蓝屏_R{_top.P4.蓝屏波动炮轮数}.*");

        lock (_stateLock)
        {
            if (_top.当前阶段 != 4) return;
            _top.P4.蓝屏波动炮轮数++;
            _top.P4.分摊方案 = null;
            ResetP4CommanderState(sa);
            _pd.Init($"P4蓝屏R{_top.P4.蓝屏波动炮轮数}");
            _pd.AddPriorities(P4BasePriorities);
            sa.DebugMsg($"现在是蓝屏波动炮 第{_top.P4.蓝屏波动炮轮数}轮");
            _top.P4.波动炮初始化记录 = true;
        }
    }

    [ScriptMethod(name: "P4_蓝屏_波动炮八方指路", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3161[05])$"],
        userControl: true, suppress: 1000)]
    public async void P4_蓝屏_波动炮八方指路(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 4) return;
        if (!await WaitUntilConditions([() => _top.P4.波动炮初始化记录])) return;

        lock (_top.P4)
        {
            if (_top.P4.蓝屏波动炮轮数 > 3) return;
            List<int> partySpreadRegion = [11, 5, 13, 3, 14, 2, 12, 4];
            var pos = new Vector3(100, 0, 114f).RotateAndExtend(Center, partySpreadRegion[sa.GetMyIndex()] * 22.5f.DegToRad());
            sa.DrawGuidance(pos, 0, 5000, $"P4_蓝屏_波动炮八方指路", sa.Data.DefaultSafeColor);
            for (int i = 0; i < 8; i++)
            {
                var dp = sa.DrawLine(Center, 0, 0, 10000, $"P4_蓝屏_波动炮指引线{i}", partySpreadRegion[i] * 22.5f.DegToRad(), 20f, 20f, sa.Data.DefaultDangerColor, draw: false);
                dp.Color = i switch
                {
                    0 or 1 => new Vector4(0.1f, 0.1f, 1, 1),
                    2 or 3 => new Vector4(0.1f, 1f, 0.1f, 1),
                    _ => new Vector4(1, 0.1f, 0.1f, 1),
                };
                sa.Method.SendDraw(DrawModeEnum.Vfx, DrawTypeEnum.Line, dp);
            }
        }
    }

    [ScriptMethod(name: "*P4_蓝屏_波动炮八方指路移除", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31614"], userControl: Debugging)]
    public void P4_蓝屏_波动炮八方指路移除(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 4) return;
        sa.Method.RemoveDraw($"P4_蓝屏_波动炮.*");
        _top.P4.波动炮初始化记录 = false;
    }

    [ScriptMethod(name: "P4_蓝屏_地震", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3156[789]|31570)$", "TargetIndex:1"],
        userControl: true)]
    public void P4_蓝屏_地震(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 4) return;
        const uint CHARIOT = 31567, DONUT_1 = 31568, DONUT_2 = 31569, DONUT_3 = 31570;

        (int outScale, int innerScale, int donutCount) = ev.ActionId switch
        {
            CHARIOT => (12, 6, 1),
            DONUT_1 => (18, 12, 2),
            DONUT_2 => (24, 18, 3),
            _ => (0, 0, 4)
        };

        string prefix = "P4_蓝屏_地震月环";
        sa.Method.RemoveDraw($"{prefix}{donutCount-1}");
        if (donutCount == 4) return;

        var dp = sa.DrawDonut(Center, 0, 10000, $"{prefix}{donutCount}", outScale, innerScale, sa.Data.DefaultDangerColor, draw: false);
        dp.Color = sa.Data.DefaultDangerColor.WithW(2.5f);
        sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Donut, dp);
    }

    [ScriptMethod(name: "P4_蓝屏_波动炮分摊目标记录", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(22393)$"], userControl: Debugging)]
    public void P4_蓝屏_波动炮分摊目标记录(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 4) return;
        lock (_stateLock)
        {
            var p4 = _top.P4;
            if (_top.当前阶段 != 4 || p4.蓝屏波动炮轮数 < 1 || p4.蓝屏波动炮轮数 > 3 || p4.分摊方案 != null) return;
            p4.分摊方案 = RecordP4StackTarget(_pd, sa.GetPlayerIdIndex((uint)ev.TargetId));
            if (p4.分摊方案 == null) return;
            sa.DebugMsg(_pd.ShowPriorities());
            TryMarkP4(sa);
        }
    }

    [ScriptMethod(name: "P4_蓝屏_分摊绘图", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31614"], userControl: true, suppress: 1000)]
    public void P4_蓝屏_分摊绘图(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 4) return;

        var plan = _top.P4.分摊方案;
        if (plan == null) return;
        bool inLeftGroup = Array.IndexOf(plan.LeftGroupPlayers, sa.GetMyIndex()) >= 0;
        int myStackTarget = inLeftGroup ? plan.LeftTargetPlayer : plan.RightTargetPlayer;
        for (int i = 0; i < 2; i++)
        {
            var targetIdx = i == 0 ? plan.LeftTargetPlayer : plan.RightTargetPlayer;
            sa.DrawRect(_top.P4.BossId, sa.Data.PartyList[targetIdx], 0, 10000,
                $"P4_蓝屏_R{_top.P4.蓝屏波动炮轮数}_分摊绘图", 0, 6, 50, targetIdx == myStackTarget ? sa.Data.DefaultSafeColor : sa.Data.DefaultDangerColor);
        }
    }

    [ScriptMethod(name: "P4_蓝屏_分摊指路", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31614"], userControl: true, suppress: 1000)]
    public void P4_蓝屏_分摊指路(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 4) return;
        var plan = _top.P4.分摊方案;
        if (plan == null) return;
        sa.DrawLine(Center, 0, 0, 6000, $"P4_蓝屏_R{_top.P4.蓝屏波动炮轮数}_分摊指引线1", 20f.DegToRad(), 20f, 20f, sa.Data.DefaultSafeColor, draw: true);
        sa.DrawLine(Center, 0, 0, 6000, $"P4_蓝屏_R{_top.P4.蓝屏波动炮轮数}_分摊指引线2", -20f.DegToRad(), 20f, 20f, sa.Data.DefaultSafeColor, draw: true);

        bool inLeftGroup = Array.IndexOf(plan.LeftGroupPlayers, sa.GetMyIndex()) >= 0;
        var myRegion = inLeftGroup ? -1 : 1;
        var extend = 0;     // TODO，不同轮数分摊位置是不同的
        var myPos = new Vector3(100, 0, 114).RotateAndExtend(Center, myRegion * 20f.DegToRad(), extend); 
        sa.DrawGuidance(myPos, 0, 10000, $"P4_蓝屏_R{_top.P4.蓝屏波动炮轮数}_分摊指路", sa.Data.DefaultSafeColor);
    }

    [ScriptMethod(name: "P4_蓝屏_第二段波动炮", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31616"], userControl: true)]
    public void P4_蓝屏_第二段波动炮(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 4) return;
        sa.DrawRect(ev.SourceId, 0, 10000, $"P4_蓝屏_第二段波动炮", 0, 6, 50, sa.Data.DefaultDangerColor);
    }

    [ScriptMethod(name: "P4_蓝屏_第二段波动炮移除", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31616"], userControl: Debugging, suppress: 1000)]
    public void P4_蓝屏_第二段波动炮移除(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 4) return;
        sa.Method.RemoveDraw($"P4_蓝屏_第二段波动炮");
    }

    [ScriptMethod(name: "*P4_蓝屏_屏蔽场地月环特效", eventType: EventTypeEnum.ActionEffect,
        eventCondition: ["ActionId:regex:^(3156[689]|31570)$", "TargetIndex:1"], userControl: true)]
    public void P4_蓝屏_屏蔽特效(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 4) return;
        if (!SpecialMode) return;
        sa.WriteVisible(sa.GetById((uint)ev.SourceId), false);
    }

    [ScriptMethod(name: "*P4_蓝屏_屏蔽第一段波动炮特效", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31614"], userControl: true)]
    public void P4_蓝屏_屏蔽第一段波动炮特效(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 4) return;
        if (!SpecialMode) return;
        sa.WriteVisible(sa.GetById(ev.SourceId), false);
    }

    [ScriptMethod(name: "*P4_蓝屏_屏蔽第二段波动炮特效", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31616"], userControl: true)]
    public void P4_蓝屏_屏蔽第二段波动炮特效(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 4) return;
        if (!SpecialMode) return;
        sa.WriteVisible(sa.GetById(ev.SourceId), false);
    }

    [ScriptMethod(name: "*P4_蓝屏_屏蔽分摊波动炮特效", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31615"], userControl: true)]
    public void P4_蓝屏_屏蔽分摊波动炮特效(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 4) return;
        if (!SpecialMode) return;
        sa.WriteVisible(sa.GetById(ev.SourceId), false);
    }

    #endregion P4 蓝屏

    private class P4StateParams
    {
        public ulong BossId = 0;
        public volatile P4StackPlan? 分摊方案;
        public int 蓝屏波动炮轮数 = 0;
        public volatile bool 波动炮初始化记录;
        public void Reset(ScriptAccessory sa)
        {
            BossId = 0;
            蓝屏波动炮轮数 = 0;
            分摊方案 = null;
        }

    }
}
