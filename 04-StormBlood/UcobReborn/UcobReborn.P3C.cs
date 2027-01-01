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
        public readonly P3CStateParams P3C = new();
    }

    #region P3C 灾厄的三重奏 3300-3350

    [ScriptMethod(name: "=============《P3C 灾厄的三重奏》=============",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P3C_灾厄的三重奏_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P3C_灾厄阶段转换",
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9956"],
        userControl: Debugging)]
    public void P3C_灾厄阶段转换(Event ev, ScriptAccessory sa)
    {
        _ucob.当前阶段 = 3300;
        _ucob.P3C.灾厄台词计数 = 0;
        sa.Method.RemoveDraw(".*");
        sa.DebugMsg($"{_ucob.当前阶段}");
    }

    [ScriptMethod(name: "P3C_台词连续技",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["Id:regex:^(650[23])$"],
        userControl: true)]
    public void P3C_台词连续技(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3300) return;
        var quoteId = ev.Id0();
        var color = new Vector4(0.4f, 1, 1, 1.5f);
        switch (quoteId)
        {
            case 0x6502:
                // 我降临于此对月长啸！召唤星降之夜！
                执行台词连续技绘图(sa, NaelQuoteSkills.凶鸟冲, 0, 5000, color);
                执行台词连续技绘图(sa, NaelQuoteSkills.月环, 5000, 3000, color);
                sa.TextInfo("分散 -> 月环", isWarning: true);
                sa.TTS("分散，然后月环");
                break;
            case 0x6503:
                // 我自月而来降临于此，召唤星降之夜！
                执行台词连续技绘图(sa, NaelQuoteSkills.月环, 0, 5000, color);
                执行台词连续技绘图(sa, NaelQuoteSkills.凶鸟冲, 5000, 3000, color);
                sa.TextInfo("月环 -> 分散", isWarning: true);
                sa.TTS("月环，然后分散");
                break;
        }
    }

    [ScriptMethod(name: "P3C_获得拘束器序列",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["Id:regex:^(650[23])$"],
        userControl: Debugging)]
    public void P3C_获得拘束器序列(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3300) return;
        var peopleIdx = _ucob.获得最近拘束器序列(ev.SourcePosition);
        _ucob.P3C.灾厄对应拘束器[2] = peopleIdx;
        _ucob.P3C.灾厄对应拘束器[0] = (peopleIdx + 1) % 3;
        _ucob.P3C.灾厄对应拘束器[1] = (peopleIdx + 2) % 3;
        sa.DebugMsg($"MT {_ucob.P3C.灾厄对应拘束器[0]}, ST {_ucob.P3C.灾厄对应拘束器[1]}, 人群 {_ucob.P3C.灾厄对应拘束器[2]}");
    }
    
    [ScriptMethod(name: "P3C_进拘束器指路", 
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(9918|9916)$", "TargetIndex:1"], 
        userControl: true)]
    public void P3C_进拘束器指路(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3300) return;
        _ucob.P3C.灾厄台词计数++;
        
        if (ev.ActionId == 9916)
        {
            for (int i = 0; i < sa.Data.PartyList.Count; i++)
            {
                if (i >= 2) continue;
                if (!Debugging && sa.GetMyIndex() != i) continue;
                var bhIdx = _ucob.P3C.灾厄对应拘束器[i];
                sa.DrawGuidance(sa.Data.PartyList[i], _ucob.拘束器坐标[bhIdx], 0, 10000, $"P3C_{_ucob.当前阶段}_进拘束器指路{i}",
                    sa.Data.DefaultSafeColor);
            }
        }
        if (_ucob.P3C.灾厄台词计数 == 2)
        {
            var peopleIdx = _ucob.P3C.灾厄对应拘束器[2];
            for (int i = 0; i < sa.Data.PartyList.Count; i++)
            {
                if (i <= 1) continue;
                if (!Debugging && sa.GetMyIndex() != i) continue;
                sa.DrawGuidance(sa.Data.PartyList[i], _ucob.拘束器坐标[peopleIdx], 0, 10000, $"P3C_{_ucob.当前阶段}_进拘束器指路{i}",
                    sa.Data.DefaultSafeColor);
            }
        }
    }
    
    [ScriptMethod(name: "P3C_以太失控后陨石流", 
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9905"],
        userControl: true, suppress: 500)]
    public void P3C_以太失控后陨石流(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 is not (3300 or 3350)) return;
        var color = new Vector4(0.4f, 1, 1, 1.5f);
        执行台词连续技绘图(sa, NaelQuoteSkills.陨石流, 0, 4000, color);
    }
        
    [ScriptMethod(name: "P3C_转阶段与刷新技能", 
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9905"],
        userControl: Debugging, suppress: 500)]
    public void P3C_转阶段与刷新技能(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3300) return;
        sa.Method.RemoveDraw(@".*_3300.*");
        
        _ucob.当前阶段 = 3350;
        _ucob.P3.获得阶段技能循环轴(_ucob.当前阶段);
        sa.DebugMsg($"{_ucob.当前阶段}");
    }

    #endregion P3C 灾厄的三重奏 3300-3350

    #region P3C Params

    private class P3CStateParams
    {
        public int 灾厄台词计数 = 0;
        public int[] 灾厄对应拘束器 = [-1, -1, -1];
    }

    #endregion P3C Params
}
