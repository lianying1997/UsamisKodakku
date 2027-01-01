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
    #region P2D 第七灵灾 2020

    [ScriptMethod(name: "=============《P2D 第七灵灾》=============",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P2D_第七灵灾_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P2D_转阶段",
        eventType: EventTypeEnum.Targetable, eventCondition: ["DataId:8161", "Targetable:False"],
        // eventType: EventTypeEnum.Director, eventCondition: ["Command:80000001", "Instance:80037569"],
        userControl: Debugging)]
    public void P2D_转阶段(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 2010) return;
        _ucob.当前阶段 = 2020;
        sa.Method.RemoveDraw($"P2[A-Z]_2010_.*");
        sa.Method.RemoveDraw($"GEN.*");
        sa.DebugMsg($"{_ucob.当前阶段}");
        
        if (sa.GetById(_ucob.P2.奈尔_ObjId) is not { } obj) return;
        // sa.AlphaModify(obj, 1f, currentAlpha => currentAlpha <= 0.6f);
    }

    [ScriptMethod(name: "P2D_指向击退位置",
        eventType: EventTypeEnum.Director, eventCondition: ["Command:80000001", "Instance:80037569"],
        userControl: true)]
    public async void P2D_指向击退位置(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 is not (2010 or 2020)) return;
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _ucob.当前阶段 == 2020,
            ])) return;

        sa.DrawGuidance(new Vector3(0, 0, -9.37f), 0, 10000, $"P2D_{_ucob.当前阶段}_指向击退位置", sa.Data.DefaultSafeColor);
        sa.DrawKnockBack(Center, 0, 10000, $"P2D_{_ucob.当前阶段}_击退范围", 1f, 10f, sa.Data.DefaultDangerColor.WithW(1.5f));
    }

    [ScriptMethod(name: "P2D_第七灵灾删除绘图与转阶段",
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(993[79])$"],
        userControl: Debugging, suppress: 500)]
    public void P2D_第七灵灾删除绘图(Event ev, ScriptAccessory sa)
    {
        var aid = ev.ActionId;
        sa.Method.RemoveDraw($".*");
        
        // 最后一段伤害 灵灾之焰 9939
        if (aid != 9939) return;
        _ucob.当前阶段 = 3000;
        sa.DebugMsg($"{_ucob.当前阶段}");
    }

    #endregion P2D 第七灵灾 2020
}
