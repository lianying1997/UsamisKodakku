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
    #region P2A 开场阶段 2000~2002

    [ScriptMethod(name: "=============《P2A 开场阶段》=============",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P2A_开场阶段_分割线(Event ev, ScriptAccessory sa)
    {
    }
    
    [ScriptMethod(name: "P2A_指向击退位置",
        eventType: EventTypeEnum.PlayActionTimeline, eventCondition: ["SourceDataId:8159", "Id:148"],
        userControl: true, suppress: 500)]
    public async void P2A_指向击退位置(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 < 1200) return;
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _ucob.当前阶段 == 2000,
            ])) return;

        sa.DrawGuidance(new Vector3(0, 0, -9.37f), 0, 10000, $"P2A_{_ucob.当前阶段}_指向击退位置", sa.Data.DefaultSafeColor);
        sa.DrawKnockBack(Center, 0, 10000, $"P2_击退范围", 1f, 10f, sa.Data.DefaultDangerColor.WithW(1.5f));
    }
    
    [ScriptMethod(name: "P2A_诸神黄昏即死区高亮",
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9912"],
        userControl: true, suppress: 500)]
    public void P2A_诸神黄昏即死区高亮(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 2000) return;
        var color = new Vector4(1, 0.2f, 0.2f, 3f);
        if (sa.GetById(ev.SourceId) is not { } obj) return;
        var dp = sa.DrawRect(obj.Position, 0, 20000, $"P2A_{_ucob.当前阶段}_诸神黄昏即死区", 0, 9, 7, color, draw: false);
        sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Straight, dp);
    }
    
    [ScriptMethod(name: "P2A_开场陨石流分散",
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9912"],
        userControl: true, suppress: 500)]
    public void P2A_开场陨石流分散(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 2000) return;
        var color = new Vector4(0.4f, 1, 1, 1.5f);
        执行台词连续技绘图(sa, NaelQuoteSkills.陨石流, 0, 20000, color);
    }
    
    [ScriptMethod(name: "P2A_开场陨石流指路",
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9912"],
        userControl: true, suppress: 500)]
    public void P2A_开场陨石流指路(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 2000) return;
        List<(int region, bool inside)> tPosList =
        [
            (6, false), (8, true), (8, false), (10, false),
            (4, true), (12, true), (4, false), (12, false)
        ];

        for (int i = 0; i < sa.Data.PartyList.Count; i++)
        {
            if (!Debugging && sa.GetMyIndex() != i) continue;
            var tPos = new Vector3(0, 0, 20).RotateAndExtend(Center, 22.5f.DegToRad() * tPosList[i].region,
                tPosList[i].inside ? -15 : 0);
            sa.DrawGuidance(sa.Data.PartyList[i], tPos, 0, 10000, $"P2A_{_ucob.当前阶段}_陨石流指路{i}", sa.Data.DefaultSafeColor);
        }
    }
    
    [ScriptMethod(name: "P2A_删除陨石流指路",
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9920"],
        userControl: Debugging, suppress: 500)]
    public void P2A_删除陨石流指路(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 2000) return;
        sa.Method.RemoveDraw($"P2A_{_ucob.当前阶段}_陨石流指路.*");
    }
    
    [ScriptMethod(name: "P2A_陨石流转阶段",
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9920"],
        userControl: Debugging, suppress: 500)]
    public void P2A_陨石流转阶段(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 > 2002) return;
        _ucob.当前阶段 = _ucob.当前阶段 switch
        {
            2001 => 2002,
            _ => 2001
        };
        sa.DebugMsg($"{_ucob.当前阶段}");
        if (_ucob.当前阶段 != 2002) return;
        sa.Method.RemoveDraw($"P2A_2000.*");
    }
    
    [ScriptMethod(name: "P2A_月华冲（初始）",
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9920"],
        userControl: true, suppress: 500)]
    public async void P2A_月华冲初始(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 is not (2000 or 2001 or 2002)) return;
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _ucob.当前阶段 == 2002,
            ])) return;
        sa.DrawCircle(sa.Data.PartyList[1], 0, 3000, $"GEN_{_ucob.当前阶段}_台词月华冲", 5f,
            sa.Data.DefaultDangerColor.WithW(1.5f));
    }

    #endregion P2A 开场阶段 2000~2002
}
