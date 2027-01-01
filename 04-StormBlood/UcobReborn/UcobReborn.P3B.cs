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
    #region P3B 黑炎的三重奏 3200-3250
    
    [ScriptMethod(name: "=============《P3B 黑炎的三重奏》=============",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P3B_黑炎的三重奏_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P3B_黑炎阶段转换",
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9955"],
        userControl: Debugging)]
    public void P3B_黑炎阶段转换(Event ev, ScriptAccessory sa)
    {
        _ucob.当前阶段 = 3200;
        _pd.Init("P3黑炎");
        _pd.AddPriorities([1, 2, 3, 4, 8, 7, 6, 5]);
        sa.DebugMsg($"{_ucob.当前阶段}");
    }
    
    [ScriptMethod(name: "P3B_黑炎指路准备",
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9955"],
        userControl: true)]
    public void P3B_黑炎指路准备(Event ev, ScriptAccessory sa)
    {
        sa.DrawGuidance(Center, 0, 4000, $"P3B_{_ucob.当前阶段}_黑炎指路场中", sa.Data.DefaultSafeColor);
        if (!SpecialMode) return;
        sa.DrawCountDown(Center, 3500, iconScale: 3f, objIdBias: 0);
        sa.TextInfo("倒计时结束后，向奈尔移动", delayMs: 3500);
    }
    
    [ScriptMethod(name: "P3B_移动方向指引",
        eventType: EventTypeEnum.PlayActionTimeline, 
        eventCondition: ["SourceDataId:regex:^(8161)$", "Id:regex:^(7747)$"], 
        userControl: true)]
    public async void P3B_移动方向指引(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3200) return;
        var spos = ev.SourcePosition;
        if (Vector3.Distance(spos, Center) < 18) return;
        
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _ucob.P3.奈尔记录阶段 == _ucob.当前阶段,
            ])) return;
        
        var myIndex = sa.GetMyIndex();
        var rad1 = _ucob.P3.奈尔方位 * 45f.DegToRad();
        var rad2 = (_ucob.P3.奈尔方位 * 2 + (myIndex <= 3 ? 15 : 1)) % 16 * 22.5f.DegToRad();
        
        sa.DrawRect(Center, 0, 1000, $"P3B_{_ucob.当前阶段}_移动方向指引1", 
            rad1, 2, 22, sa.Data.DefaultDangerColor.WithW(2f));
        sa.DrawFan(Center, 0, 1000, $"P3B_{_ucob.当前阶段}_移动方向指引2", 
            45f.DegToRad(), rad2, 22, 20, sa.Data.DefaultDangerColor.WithW(2f));
        
        sa.DrawRect(Center, 1000, 7500, $"P3B_{_ucob.当前阶段}_移动方向指引1", 
            rad1, 2, 22, sa.Data.DefaultSafeColor.WithW(2f));
        sa.DrawFan(Center, 1000, 7500, $"P3B_{_ucob.当前阶段}_移动方向指引2", 
            45f.DegToRad(), rad2, 22, 20, sa.Data.DefaultSafeColor.WithW(2f));
    }

    [ScriptMethod(name: "P3B_出发提示",
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9901", "TargetIndex:1"],
        userControl: true, suppress: 10000)]
    public void P3B_出发提示(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3200) return;
        sa.TextInfo("走走走", destroyMs: 2000, isWarning: true);
        sa.TTS("走走走");
    }
    
    [ScriptMethod(name: "P3B_黑炎机制点名收集",
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:regex:^(0027)$"],
        userControl: Debugging)]
    public void P3B_黑炎机制点名收集(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3200) return;
        lock (_stateLock)
        {
            var iconId = ev.Id0();
            var priVal = iconId switch
            {
                0x0027 => 10, // 分摊
                _ => 0
            };
            var tidx = sa.GetPlayerIdIndex((uint)ev.TargetId);
            if (!sa.IsValidPartyIndex(tidx)) return;
            _pd.AddPriority(tidx, priVal);
            _pd.AddActionCount();
            sa.DebugMsg($"{sa.GetPlayerJobByIndex(tidx)} 被点名 分摊", priVal + _pd.ActionCount);
            if (_pd.ActionCount != 4) return;
            sa.DebugMsg($"黑炎机制点名收集完毕", 30);
        }
    }

    [ScriptMethod(name: "P3B_踩塔分摊指路",
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:regex:^(0027)$"],
        userControl: true, suppress: 2000)]
    public async void P3B_踩塔分摊指路(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3200) return;
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _pd.ActionCount == 4,
            ])) return;
        
        // 塔的方位固定，为奈尔方位 +1 +3 +5 +7，可根据优先级分配塔
        // 分摊位置固定，为奈尔方位 +4

        var naelRegion = _ucob.P3.奈尔方位;
        int[] towerRegion = [
            (naelRegion + 7) % 8, (naelRegion + 5) % 8, (naelRegion + 3) % 8, (naelRegion + 1) % 8
        ];
        var stackPos = new Vector3(0, 0, -8.5f).RotateAndExtend(Center, naelRegion * 45f.DegToRad());
        
        for (int i = 0; i < sa.Data.PartyList.Count; i++)
        {
            if (!Debugging && sa.GetMyIndex() != i) continue;
            var member = sa.Data.PartyList[i];
            var priRank = _pd.GetRankOfKey(i);
            if (priRank <= 3)
            {
                var targetTowerPos = new Vector3(0, 0, 14).RotateAndExtend(Center, towerRegion[priRank] * 45f.DegToRad());
                sa.DrawGuidance(member, targetTowerPos, 0, 5200, 
                    $"P3B_{_ucob.当前阶段}_踩塔分摊指路{i}准备", sa.Data.DefaultDangerColor);
                sa.DrawGuidance(member, targetTowerPos, 5200, 2000, 
                    $"P3B_{_ucob.当前阶段}_踩塔分摊指路{i}踩塔", sa.Data.DefaultSafeColor);
                sa.DrawCircle(targetTowerPos, 0, 5200, 
                    $"P3B_{_ucob.当前阶段}_踩塔分摊指路{i}塔危险区", 5f, sa.Data.DefaultDangerColor.WithW(2f));

                if (sa.GetMyIndex() == i)
                {
                    sa.TextInfo(SpecialMode ? "倒计时结束后，再进塔" : "等待一次超新星，再进塔", destroyMs: 3200, isWarning: true);
                    sa.TTS("稍后进塔");
                }
                if (SpecialMode)
                    sa.DrawCountDown(targetTowerPos, 200, objIdBias: (uint)i);
            }
            else
            {
                sa.DrawGuidance(member, stackPos, 0, 5000, $"P3B_{_ucob.当前阶段}_踩塔分摊指路{i}", sa.Data.DefaultSafeColor);
                if (!SpecialMode || sa.GetMyIndex() != i) continue;
                sa.DrawOmen(stackPos, 453, 0, 5000, new(4, 8, 4));
            }
        }
    }
    
    [ScriptMethod(name: "P3B_转阶段与刷新技能",
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9951"],
        userControl: Debugging, suppress: 500)]
    public void P3B_转阶段与刷新技能(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3200) return;
        sa.Method.RemoveDraw(@".*_3200.*");
        
        _ucob.当前阶段 = 3250;
        _ucob.P3.获得阶段技能循环轴(_ucob.当前阶段);
        sa.DebugMsg($"{_ucob.当前阶段}");
    }


    #endregion P3B 黑炎的三重奏 3200-3250
}
