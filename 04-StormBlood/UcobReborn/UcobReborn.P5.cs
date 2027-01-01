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
        public readonly P5StateParams P5 = new();
    }

    #region P5

    [ScriptMethod(name: "———————— 《P5》 ————————",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P5_分割线(Event ev, ScriptAccessory sa)
    {
    }
    
    [ScriptMethod(name: "P5_转阶段", 
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9970", "TargetIndex:1"], 
        userControl: Debugging)]
    public void P5_转阶段(Event ev, ScriptAccessory sa)
    {
        _ucob.当前阶段 = 5000;
        sa.Method.RemoveDraw(".*");
    }
    
    [ScriptMethod(name: "P5_无尽顿悟分摊", 
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9964"],
        userControl: true)]
    public void P5_无尽顿悟分摊(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 5000) return;
        _ucob.P5.分摊轮数++;
        sa.TextInfo($"分摊 #{_ucob.P5.分摊轮数}", destroyMs: 4000, isWarning: true);
        sa.TTS($"分摊第{_ucob.P5.分摊轮数}轮");
        var color = sa.Data.DefaultSafeColor.WithW(3);
        sa.DrawCircle(ev.TargetId, 0, 6000, $"P5_{_ucob.当前阶段}_无尽顿悟分摊", 4f, color, byTime: true);
    }
    
    [ScriptMethod(name: "P5_死亡轮回死刑", 
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9962"],
        userControl: true)]
    public void P5_死亡轮回死刑(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 5000) return;
        _ucob.P5.死刑轮数++;
        var destroyMs = 6500 + 1000 * _ucob.P5.死刑轮数;
        sa.TextInfo($"死刑 #{_ucob.P5.死刑轮数}", destroyMs: 4000, isWarning: true);
        sa.TTS($"死刑第{_ucob.P5.死刑轮数}轮");
        var color = sa.GetMyIndex() <= 1 ? sa.Data.DefaultSafeColor.WithW(3) : sa.Data.DefaultDangerColor.WithW(3);
        sa.DrawCircle(ev.TargetId, 0, destroyMs, $"P5_{_ucob.当前阶段}_死亡轮回死刑", 4f, color);
    }
    
    [ScriptMethod(name: "P5_百京核爆地火（起爆）", 
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9968"],
        userControl: true)]
    public void P5_百京核爆地火起爆(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 5000) return;
        var spos = ev.SourcePosition;
        var srot = ev.SourceRotation;
        var explodeColor = new Vector4(0f, 1f, 1f, 1.5f);
        var warnColor = new Vector4(0f, 0.5f, 1f, 1f);
        
        // 故意让第二枚告警延长一段时间，避免消失 -> 出现过于突兀
        int[] destroyMs = [4000, 4250, 6000];
        
        for (int i = 0; i < 3; i++)
        {
            var pos = spos.RotateAndExtend(spos, srot, i * 8);
            var color = i == 0 ? explodeColor : warnColor.WithW(0.8f / i);
            sa.DrawCircle(pos, 0, destroyMs[i], $"P5_百京核爆_起爆源", 6f, color, byTime: i == 0);
        }
    }
    
    [ScriptMethod(name: "P5_百京核爆地火（后续）", 
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(996[89])$", "TargetIndex:1"],
        userControl: true)]
    public void P5_百京核爆地火后续(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 5000) return;
        var srot = ev.SourceRotation;
        var spos = ev.SourcePosition;
        var explodeColor = new Vector4(0f, 1f, 1f, 1.5f);
        var warnColor = new Vector4(0f, 0.5f, 1f, 1f);
        
        // 故意让第二枚告警延长一段时间，避免消失 -> 出现过于突兀
        int[] destroyMs = [1500, 1750, 3000];
        
        for (int i = 0; i < 3; i++)
        {
            var pos = spos.RotateAndExtend(spos, srot, (i + 1) * 8);
            var color = i == 0 ? explodeColor : warnColor.WithW(0.8f / i);
            sa.DrawCircle(pos, 0, destroyMs[i], $"P5_百京核爆_后续", 6f, color, byTime: i == 0);
        }
    }

    #endregion P5

    #region P5 Params

    private class P5StateParams
    {
        public int 分摊轮数 = 0;
        public int 死刑轮数 = 0;
    }

    #endregion P5 Params
}
