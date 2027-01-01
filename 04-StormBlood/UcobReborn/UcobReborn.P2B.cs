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
        public readonly P2BStateParams P2B = new();
    }

    #region P2B 龙神的加护 2010
    
    [ScriptMethod(name: "=============《P2B 龙神的加护》=============",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P2B_龙神的加护_分割线(Event ev, ScriptAccessory sa)
    {
    }
    
    [ScriptMethod(name: "P2B_龙神的加护_转阶段", 
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9922"],
        userControl: Debugging)]
    public void P2B_龙神的加护_转阶段(Event ev, ScriptAccessory sa)
    {
        _ucob.当前阶段 = 2010;
        _ucob.P2.奈尔_ObjId = ev.SourceId;
        sa.Method.RemoveDraw(@".*");
        sa.DebugMsg($"{_ucob.当前阶段}");
        _pd.Init("P2死宣");
    }
    
    [ScriptMethod(name: "P2B_奈尔透明化", 
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9922"],
        userControl: Debugging)]
    public void P2B_奈尔透明化(Event ev, ScriptAccessory sa)
    {
        if (sa.GetById(ev.SourceId) is not { } obj) return;
        sa.AlphaModify(obj, 0.5f);
    }
    
    [ScriptMethod(name: "P2B_火龙连线分摊范围与指路", 
        eventType: EventTypeEnum.Tether, eventCondition: ["Id:0005"],
        userControl: true)]
    public void P2B_火龙连线分摊范围与指路(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 2010) return;
        sa.DebugMsg($"上一轮受击玩家：{string.Join(", ", _ucob.P2B.烈火球受击玩家.Select(x => sa.GetPlayerJobByIndex(x)))}");
        
        var myObj = sa.Data.MyObject;
        if (myObj == null) return;
        var tIdx = sa.GetPlayerIdIndex((uint)ev.TargetId);
        if (!sa.IsValidPartyIndex(tIdx)) return;
        
        _ucob.P2B.烈火球轮数++;
        sa.DebugMsg($"火龙连线 {sa.GetPlayerJobByIndex(tIdx)} 第 {_ucob.P2B.烈火球轮数} 轮");

        switch (_ucob.P2B.烈火球轮数)
        {
            case 3:
                sa.TextInfo("先雷，后火");
                sa.TTS("先雷，后火");
                break;
            case 4:
                sa.TextInfo("先火，后雷");
                sa.TTS("先火，后雷");
                break;
        }
        
        var draw = sa.DrawCircle(ev.TargetId, 0, 5200, 
            $"P2B_{_ucob.当前阶段}_火龙连线分摊范围", 4, sa.Data.DefaultSafeColor, draw: false);
        sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Circle, draw, dp =>
        {
            var myIndex = sa.GetMyIndex();
            var fireDanger = myObj.HasStatus(464) ||
                             (_ucob.P2B.烈火球轮数 == 2 && tIdx != myIndex && _ucob.P2B.烈火球受击玩家.Contains(myIndex)) ||
                             (_ucob.P2B.烈火球轮数 == 3 && tIdx != myIndex && _ucob.P2B.烈火球受击玩家.Contains(myIndex));
            dp.Color = (fireDanger ? sa.Data.DefaultDangerColor : sa.Data.DefaultSafeColor).WithW(1.5f);
        });
    }
    
    [ScriptMethod(name: "P2B_火龙连线受击玩家刷新", 
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9925"], 
        userControl: Debugging, suppress: 500)]
    public void P2B_火龙连线受击玩家刷新(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 2010) return;
        _ucob.P2B.烈火球受击玩家.Clear();
        _ucob.P2B.烈火球受击玩家记录轮数 = _ucob.P2B.烈火球轮数;
    }

    [ScriptMethod(name: "P2B_火龙连线受击玩家记录", 
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9925"], 
        userControl: Debugging)]
    public async void P2B_火龙连线受击玩家记录(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 2010) return;
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _ucob.P2B.烈火球受击玩家记录轮数 == _ucob.P2B.烈火球轮数,
            ])) return;
        var tIdx = sa.GetPlayerIdIndex((uint)ev.TargetId);
        if (!sa.IsValidPartyIndex(tIdx)) return;
        _ucob.P2B.烈火球受击玩家.Add(tIdx);
    }
    
    [ScriptMethod(name: "P2B_火龙连线分摊范围与指路删除", 
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9925", "TargetIndex:1"], 
        userControl: Debugging)]
    public void P2B_火龙连线分摊范围删除(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 2010) return;
        sa.Method.RemoveDraw(@"P2B_\d{4}_火龙连线分摊范围");
        sa.Method.RemoveDraw(@"P2B_\d{4}_火龙连线分摊指路");
    }
    
    [ScriptMethod(name: "P2B_雷点名范围", 
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9927"],
        userControl: true)]
    public void P2B_雷点名范围(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 2010) return;
        var color = new Vector4(0.4f, 0.2f, 1f, 2f);
        sa.DrawCircle(ev.TargetId, 0, 6000, $"P2B_雷点名范围", 5f, color);
        // if (!Debugging && sa.GetPlayerIdIndex((uint)ev.TargetId) != sa.GetMyIndex()) return;
        if (!SpecialMode) return;
        sa.DrawLockOn(ev.TargetId, 507, 0, 6000, 1.5f, 7f / 6f);
    }
    
    [ScriptMethod(name: "P2B_雷点名范围删除", 
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9928"],
        userControl: true)]
    public void P2B_雷点名范围删除(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 2010) return;
        sa.Method.RemoveDraw(@"P2B_雷点名范围");
    }
    
    private void 执行台词连续技绘图(ScriptAccessory sa,
        NaelQuoteSkills nqs, int delayMs, int destroyMs, Vector4 color)
    {
        switch (nqs)
        {
            case NaelQuoteSkills.钢铁:
                sa.DrawCircle(_ucob.P2.奈尔_ObjId, delayMs, destroyMs, $"GEN_{_ucob.当前阶段}_台词钢铁", 8.55f, color);
                break;
            case NaelQuoteSkills.月环:
                sa.DrawDonut(_ucob.P2.奈尔_ObjId, delayMs, destroyMs, $"GEN_{_ucob.当前阶段}_台词月环", 22, 6, color);
                break;
            case NaelQuoteSkills.分摊:
                sa.DrawCircle(Center, delayMs, destroyMs, $"GEN_{_ucob.当前阶段}_台词分摊", 4, color);
                if (!SpecialMode) break;
                sa.DrawOmen(Center, 453, delayMs, destroyMs, new(4, 8, 4));
                break;
            case NaelQuoteSkills.月华冲:
                var dp = sa.DrawCircle(_ucob.P2.奈尔_ObjId, delayMs, destroyMs, 
                    $"GEN_{_ucob.当前阶段}_台词月华冲", 5f, color, draw: false);
                dp.SetEnmityOrder(true, 1);
                sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Circle, dp);
                break;
            case NaelQuoteSkills.凶鸟冲:
                for (int i = 0; i < sa.Data.PartyList.Count; i++)
                    sa.DrawCircle(sa.Data.PartyList[i], delayMs, destroyMs, 
                        $"GEN_{_ucob.当前阶段}_台词凶鸟冲{i}", 3f, color, byTime: true);
                break;
            case NaelQuoteSkills.陨石流:
                for (int i = 0; i < sa.Data.PartyList.Count; i++)
                    sa.DrawCircle(sa.Data.PartyList[i], delayMs, destroyMs, 
                        $"GEN_{_ucob.当前阶段}_台词陨石流{i}", 4f, color);
                break;
            default:
                break;
        };
    }

    [ScriptMethod(name: "P2B_台词连续技", 
        eventType: EventTypeEnum.NpcYell, eventCondition: ["Id:regex:^(649[234567]|650[01])$"], 
        userControl: true)]
    public async void P2B_台词连续技(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 2010) return;
        var quoteId = ev.Id0();
        var color = new Vector4(0.4f, 1, 1, 1.5f);
        switch (quoteId)
        {
            case 0x6492:
                // 月光啊！照亮铁血霸道！
                执行台词连续技绘图(sa, NaelQuoteSkills.月环, 0, 5000, color);
                执行台词连续技绘图(sa, NaelQuoteSkills.钢铁, 5000, 3000, color);
                sa.TextInfo("月环 -> 钢铁", isWarning: true);
                sa.TTS("月环，然后钢铁");
                break;
            case 0x6493:
                // 月光啊！用你的炽热烧尽敌人！
                执行台词连续技绘图(sa, NaelQuoteSkills.月环, 0, 5000, color);
                执行台词连续技绘图(sa, NaelQuoteSkills.分摊, 5000, 3000, sa.Data.DefaultSafeColor);
                sa.TextInfo("月环 -> 分摊", isWarning: true);
                sa.TTS("月环，然后分摊");
                break;
            case 0x6494:
                // 被炽热灼烧过的轨迹，乃成铁血霸道！
                执行台词连续技绘图(sa, NaelQuoteSkills.分摊, 0, 5000, sa.Data.DefaultSafeColor);
                执行台词连续技绘图(sa, NaelQuoteSkills.钢铁, 5000, 3000, color);
                sa.TextInfo("分摊 -> 钢铁", isWarning: true);
                sa.TTS("分摊，然后钢铁");
                break;
            case 0x6495:
                // 炽热燃烧！给予我月亮的祝福！
                执行台词连续技绘图(sa, NaelQuoteSkills.分摊, 0, 5000, sa.Data.DefaultSafeColor);
                执行台词连续技绘图(sa, NaelQuoteSkills.月环, 5000, 3000, color);
                sa.TextInfo("分摊 -> 月环", isWarning: true);
                sa.TTS("分摊，然后月环");
                break;
            case 0x6496:
                // 我降临于此，征战铁血霸道！
                执行台词连续技绘图(sa, NaelQuoteSkills.凶鸟冲, 0, 5000, color);
                执行台词连续技绘图(sa, NaelQuoteSkills.钢铁, 5000, 3000, color);
                sa.TextInfo("分散 -> 钢铁", isWarning: true);
                sa.TTS("分散，然后钢铁");
                break;
            case 0x6497:
                // 我降临于此，对月长啸！
                执行台词连续技绘图(sa, NaelQuoteSkills.凶鸟冲, 0, 5000, color);
                执行台词连续技绘图(sa, NaelQuoteSkills.月环, 5000, 3000, color);
                sa.TextInfo("分散 -> 月环", isWarning: true);
                sa.TTS("分散，然后月环");
                break;
            case 0x6500:
                // 超新星啊，更加闪耀吧！在星降之夜，称赞红月！
                执行台词连续技绘图(sa, NaelQuoteSkills.陨石流, 12000, 3000, color);
                执行台词连续技绘图(sa, NaelQuoteSkills.月华冲, 15000, 2000, color);
                var runId1 = _runId;
                var phase1 = _ucob.当前阶段;
                await Task.Delay(8000);
                if (_runId != runId1 || _ucob.当前阶段 != phase1) return;
                sa.TextInfo("保持分散", isWarning: true);
                sa.TTS("保持分散");
                break;
            case 0x6501:
                // 超新星啊，更加闪耀吧！照亮红月下炽热之地！
                执行台词连续技绘图(sa, NaelQuoteSkills.月华冲, 13000, 3000, color);
                执行台词连续技绘图(sa, NaelQuoteSkills.分摊, 15000, 2000, sa.Data.DefaultSafeColor);
                var runId2 = _runId;
                var phase2 = _ucob.当前阶段;
                await Task.Delay(8000);
                if (_runId != runId2 || _ucob.当前阶段 != phase2) return;
                sa.TextInfo("奈尔上天后，当前T分散，人群分摊", isWarning: true);
                sa.TTS("当前T分散，人群分摊");
                break;
        }
    }
    
    [ScriptMethod(name: "P2B_死宣记录", 
        eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:210"], 
        userControl: Debugging)]
    public void P2B_死宣记录(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 2010) return;
        if (ev.SourceId != 0xE0000000) return;
        var idx = sa.GetPlayerIdIndex((uint)ev.TargetId);
        if (!sa.IsValidPartyIndex(idx)) return;
        var time = ev.DurationMilliseconds();
        var priVal = time switch
        {
            > 15000 => 10,
            > 9000 => 20,
            _ => 30
        };
        _pd.AddPriority(idx, priVal);
        sa.DebugMsg($"{sa.GetPlayerJobByIndex(idx)} 死宣{4 - priVal / 10}", order: 30 - priVal);
        
        if (priVal != 30) return;
        _ucob.P2B.死宣一记录完毕 = true;
    }

    [ScriptMethod(name: "P2B_救世之翼预指路",
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9930"],
        userControl: true)]
    public async void P2B_救世之翼预指路(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 2010) return;
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _ucob.P2B.死宣一记录完毕,
            ])) return;

        var castIdx = _ucob.P2B.救世之翼序号;
        var targetEntry = _pd.GetEntryAtRank(castIdx, true);
        var tIdx = targetEntry.Key;
        _ucob.P2B.救世之翼序号++;
        
        if (!Debugging && tIdx != sa.GetMyIndex()) return;
        var tPos = ev.EffectPosition;
        var dpName = $"P2B_{_ucob.当前阶段}_{tIdx}_死宣_准备吃圈";
        sa.DrawGuidance(sa.Data.PartyList[tIdx], tPos, 0, 4500, dpName, sa.Data.DefaultDangerColor);
        
    }

    [ScriptMethod(name: "P2B_救世之翼指路",
        eventType: EventTypeEnum.ObjectChanged, eventCondition: ["Operate:Add", "DataId:2003412"],
        userControl: true)]
    public async void P2B_救世之翼指路(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 2010) return;
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _ucob.P2B.死宣一记录完毕,
            ])) return;
        
        var foodIdx = _ucob.P2B.贡品序号;
        _ucob.P2B.贡品序号++;
        var targetEntry = _pd.GetEntryAtRank(foodIdx, true);
        var tIdx = targetEntry.Key;
        sa.Method.RemoveDraw($"P2B_{_ucob.当前阶段}_{tIdx}_死宣_准备吃圈");
        
        // 画范围
        var dpRangeName = $"P2B_{_ucob.当前阶段}_{tIdx}_{ev.SourceId}_死宣_范围";
        if (tIdx != sa.GetMyIndex())
            sa.DrawCircle(ev.SourceId, 0, 4500, dpRangeName, 1.25f, new Vector4(1, 0, 0, 4));
        
        // 画指路
        if (!Debugging && tIdx != sa.GetMyIndex()) return;
        var tPos = ev.SourcePosition;
        var dpGuideName = $"P2B_{_ucob.当前阶段}_{tIdx}_{ev.SourceId}_死宣_去吃圈";
        sa.DrawGuidance(sa.Data.PartyList[tIdx], tPos, 0, 4500, dpGuideName, sa.Data.DefaultSafeColor);
    }
    
    [ScriptMethod(name: "P2B_死宣解除删除相关绘图",
        eventType: EventTypeEnum.StatusRemove, eventCondition: ["StatusID:210"],
        userControl: Debugging)]
    public void P2B_死宣解除删除相关绘图(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 2010) return;
        if (ev.SourceId != 0xE0000000) return;
        var tIdx = sa.GetPlayerIdIndex((uint)ev.TargetId);
        if (!sa.IsValidPartyIndex(tIdx)) return;
        var removeDrawName = @$"P2B_{_ucob.当前阶段}_{tIdx}_\d+_死宣.*";
        sa.Method.RemoveDraw(removeDrawName);
        
        // 若此时场上再没有人有死宣 Buff，字典恢复
        foreach (var member in sa.Data.PartyList)
        {
            if (sa.GetById(member) is not { } obj) continue;
            if (((IPlayerCharacter)obj).HasStatus(210)) return;
        }
        _pd.Init("P2死宣");
        _ucob.P2B.死宣参数重置();
        sa.DebugMsg($"死宣参数重置");
    }
    
    [ScriptMethod(name: "P2B_贡品消失删除相关绘图",
        eventType: EventTypeEnum.ObjectChanged, eventCondition: ["Operate:Remove", "DataId:2003412"],
        userControl: Debugging)]
    public void P2B_贡品消失删除相关绘图(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 2010) return;
        var sid = ev.SourceId;
        var removeDrawName = @$"P2B_{_ucob.当前阶段}_\d_{sid}_死宣.*";
        sa.Method.RemoveDraw(removeDrawName);
    }
    
    #endregion P2B 龙神的加护 2010

    #region P2B Params

    private class P2BStateParams
    {
        public bool 死宣一记录完毕 = false;
        public int 救世之翼序号 = 0;
        public int 贡品序号 = 0;
        public int 烈火球轮数 = 0;
        public int 烈火球受击玩家记录轮数 = 0;
        public List<int> 烈火球受击玩家 = [];

        public void 死宣参数重置()
        {
            死宣一记录完毕 = false;
            救世之翼序号 = 0;
            贡品序号 = 0;
        }
    }

    #endregion P2B Params
}
