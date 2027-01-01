using System;
using KodakkuAssist.Module.GameEvent;
using KodakkuAssist.Script;
using KodakkuAssist.Module.GameEvent.Struct;
using KodakkuAssist.Module.Draw;
using KodakkuAssist.Data;
using KodakkuAssist.Module.Draw.Manager;
using KodakkuAssist.Module.GameEvent.Types;
using KodakkuAssist.Extensions;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Numerics;
using Newtonsoft.Json;
using System.Linq;
using System.Globalization;
using System.Runtime.CompilerServices;
using Dalamud.Plugin.Services;
using Dalamud.Utility.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace UsamisKodakku.Scripts._04_StormBlood.UcobReborn;

public partial class UcobReborn
{
    private partial class RuntimeParams
    {
        public readonly P4StateParams P4 = new();
    }

    #region P4

    [ScriptMethod(name: "———————— 《P4》 ————————",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P4_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P4_拉怪位置显示",
        eventType: EventTypeEnum.Targetable, eventCondition: ["DataId:8161", "Targetable:True"],
        userControl: Debugging)]
    public void P4_拉怪位置显示(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 4000) return;
        for (int i = 0; i < 2; i++)
        {
            if (!Debugging && sa.GetMyIndex() != i) continue;
            sa.DrawGuidance(sa.Data.PartyList[i], _ucob.拉怪位置, 0, 5000,
                $"P4_{_ucob.当前阶段}_拉怪位置", sa.Data.DefaultSafeColor);
        }

        var color = new Vector4(1f, 0.5f, 0.5f, 0.75f);
        sa.DrawCircle(_ucob.拉怪位置, 0, 140000, $"P4_{_ucob.当前阶段}_拉怪位置", 1f, color);
    }
    
    [ScriptMethod(name: "P4_双Boss中心显示",
        eventType: EventTypeEnum.Targetable, eventCondition: ["DataId:8161", "Targetable:True"],
        userControl: Debugging)]
    public void P4_双Boss中心显示(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 4000) return;
        var twin = 查找并记录双塔尼亚(sa, requireTargetable: true) ?? 查找并记录双塔尼亚(sa, requireTargetable: false);
        var twinId = twin?.GameObjectId ?? _ucob.P1.双塔尼亚_ObjId;
        if (twinId != 0)
        {
            sa.DrawCircle(twinId, 0, Int32.MaxValue,
                $"P4_{_ucob.当前阶段}_双塔尼亚中心点_内圆", 0.4f, new Vector4(1, 0, 0, 2), drawMode: DrawModeEnum.Imgui);
            sa.DrawDonut(twinId, 0, Int32.MaxValue,
                $"P4_{_ucob.当前阶段}_双塔尼亚中心点_外环", 0.5f, 0.4f, new Vector4(0, 1, 1, 1), drawMode: DrawModeEnum.Imgui);
        }
        sa.DrawCircle(_ucob.P2.奈尔_ObjId, 0, Int32.MaxValue, 
            $"P4_{_ucob.当前阶段}_奈尔中心点_内圆", 0.4f, new Vector4(1, 0, 0, 2), drawMode: DrawModeEnum.Imgui);
        sa.DrawDonut(_ucob.P2.奈尔_ObjId, 0, Int32.MaxValue, 
            $"P4_{_ucob.当前阶段}_奈尔中心点_外环", 0.5f, 0.4f, new Vector4(0, 1, 1, 1), drawMode: DrawModeEnum.Imgui);
    }

    [ScriptMethod(name: "P4_第一次垂直下落",
        eventType: EventTypeEnum.Targetable, eventCondition: ["DataId:8161", "Targetable:True"],
        userControl: Debugging)]
    public void P4_第一次垂直下落(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 4000) return;
        垂直下落绘图(sa);
    }
    
    [ScriptMethod(name: "P4_第二次垂直下落",
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9897", "TargetIndex:1"],
        userControl: Debugging)]
    public void P4_第二次垂直下落(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 4000) return;
        垂直下落绘图(sa);
    }
    
    [ScriptMethod(name: "P4_液体地狱引导范围",
        eventType: EventTypeEnum.ActionEffect, 
        eventCondition: ["ActionId:regex:^(9896)$", "TargetIndex:1"],
        userControl: true)]
    public void P4_液体地狱引导范围(Event ev, ScriptAccessory sa)
    {
        // 液体地狱只会在垂直下落后
        if (_ucob.当前阶段 != 4000) return;
        液体地狱引导范围绘图(sa, phaseKeep: true);
    }
    
    [ScriptMethod(name: "P4_台词连续技",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["Id:regex:^(650[4567])$"],
        userControl: Debugging)]
    public void P4_台词连续技(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 4000) return;
        var quoteId = ev.Id0();
        var color = new Vector4(0.4f, 1, 1, 1.5f);
        switch (quoteId)
        {
            case 0x6504:
                // 钢铁燃烧吧！成为我降临于此的刀剑吧！
                执行台词连续技绘图(sa, NaelQuoteSkills.钢铁, 0, 5000, color);
                执行台词连续技绘图(sa, NaelQuoteSkills.分摊, 5000, 3000, sa.Data.DefaultSafeColor);
                执行台词连续技绘图(sa, NaelQuoteSkills.凶鸟冲, 8000, 3000, color);
                执行分散方向绘图(sa, 8000, 8000);
                sa.TextInfo("钢铁 -> 分摊 -> 分散", destroyMs: 5000, isWarning: true);
                sa.TTS("钢铁、分摊，然后分散");
                break;
            case 0x6505:
                // 钢铁成为我降临于此的燃烧之剑！
                执行台词连续技绘图(sa, NaelQuoteSkills.钢铁, 0, 5000, color);
                执行台词连续技绘图(sa, NaelQuoteSkills.凶鸟冲, 5000, 3000, color);
                执行台词连续技绘图(sa, NaelQuoteSkills.分摊, 8000, 3000, sa.Data.DefaultSafeColor);
                执行分散方向绘图(sa, 11000, 5000);
                sa.TextInfo("钢铁 -> 分散 -> 分摊", destroyMs: 5000, isWarning: true);
                sa.TTS("钢铁、分散，然后分摊");
                break;
            case 0x6506:
                // 我自月而来降临于此，踏过炽热之地！
                执行台词连续技绘图(sa, NaelQuoteSkills.月环, 0, 5000, color);
                执行台词连续技绘图(sa, NaelQuoteSkills.凶鸟冲, 5000, 3000, color);
                执行台词连续技绘图(sa, NaelQuoteSkills.分摊, 8000, 3000, sa.Data.DefaultSafeColor);
                执行分散方向绘图(sa, 11000, 5000);
                sa.TextInfo("月环 -> 分散 -> 分摊", destroyMs: 5000, isWarning: true);
                sa.TTS("月环、分散，然后分摊");
                break;
            case 0x6507:
                // 我自月而来携钢铁降临于此！
                执行台词连续技绘图(sa, NaelQuoteSkills.月环, 0, 5000, color);
                执行台词连续技绘图(sa, NaelQuoteSkills.钢铁, 5000, 3000, color);
                执行台词连续技绘图(sa, NaelQuoteSkills.凶鸟冲, 8000, 3000, color);
                执行分散方向绘图(sa, 8000, 8000);
                sa.TextInfo("月环 -> 钢铁 -> 分散", destroyMs: 5000, isWarning: true);
                sa.TTS("月环、钢铁，然后分散");
                break;
        }
    }

    private void 执行分散方向绘图(ScriptAccessory sa, int delayMs, int destroyMs)
    {
        List<float> rotDegs = [20, -20, 105, -105, 60, -60, 150, -150];
        var baseRad = _ucob.拉怪位置.GetRadian(Center);
        var myIndex = sa.GetMyIndex();

        for (int i = 0; i < 8; i++)
        {
            var width = i == myIndex ? 20f : 10f;
            var color = i == myIndex ? sa.Data.DefaultSafeColor : Vector4.One;
            sa.DrawLine(Center, 0, delayMs, destroyMs, $"P4_{_ucob.当前阶段}_分散方向绘图",
                baseRad + rotDegs[i].DegToRad(), width, 25, color);
        }
    }

    [ScriptMethod(name: "P4_黑球指路计算",
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9902"],
        userControl: Debugging)]
    public async void P4_黑球指路计算(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 4000) return;

        if (!await WaitUntilConditions(
            conditions:
            [
                () => _pd.GetEntryAtRank(2, true).Value >= 100,
            ])) return;

        var keys = _pd.SelectHighestEntries(3).Select(x => x.Key).ToArray();
        _ucob.P4.求解黑球撞球序列(keys);
    }

    [ScriptMethod(name: "P4_黑球指路与TTS",
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9902"],
        userControl: true)]
    public async void P4_黑球指路与TTS(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 4000) return;

        if (!await WaitUntilConditions(
            conditions:
            [
                () => !_ucob.P4.黑球撞球序列.Contains(-1)
            ])) return;

        for (int i = 0; i < 3; i++)
        {
            var playerIndex = _ucob.P4.黑球撞球序列[i];
            if (!Debugging && sa.GetMyIndex() != playerIndex) continue;

            var tPos = _ucob.拘束器坐标[i];
            sa.DrawGuidance(sa.Data.PartyList[playerIndex], tPos, 0, 5500, 
                $"P4_{_ucob.当前阶段}_黑球指路", sa.Data.DefaultSafeColor);

            var ttsStr = i == 2 ? "旋风后撞球" : "撞球后旋风";
            sa.DebugMsg($"{sa.GetPlayerJobByIndex(playerIndex)} 撞 {i + 1}: {ttsStr}", order: i);
            if (sa.GetMyIndex() != playerIndex) continue;
            sa.TextInfo(ttsStr, isWarning: true);
            sa.TTS(ttsStr);
        }
    }

    [ScriptMethod(name: "P4_黑球计算重置",
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9902"],
        userControl: Debugging)]
    public void P4_黑球计算重置(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 4000) return;
        _pd.Init($"P4黑球");
        _ucob.P4.黑球撞球序列 = [-1, -1, -1];
    }

    #endregion P4

    #region P4 Params

    private class P4StateParams
    {
        public int[] 黑球撞球序列 = [-1, -1, -1];

        public int 求解黑球撞球序列(int[] targetPlayerKeys)
        {
            黑球撞球序列 = [-1, -1, -1];
            if (targetPlayerKeys is not { Length: 3 } ||
                targetPlayerKeys.Any(player => player is < 4 or > 7) ||
                targetPlayerKeys.Distinct().Count() != targetPlayerKeys.Length)
                return -1;

            foreach (var player in targetPlayerKeys.Where(player => player != 7))
                黑球撞球序列[player - 4] = player;

            if (targetPlayerKeys.Contains(7))
            {
                var unassignedBall = -1;
                for (var i = 0; i < 黑球撞球序列.Length; i++)
                {
                    if (黑球撞球序列[i] != -1) continue;
                    unassignedBall = i;
                    break;
                }
                if (unassignedBall == -1) return -1;
                黑球撞球序列[unassignedBall] = 7;
            }

            return 0;
        }
    }

    #endregion P4 Params
}
