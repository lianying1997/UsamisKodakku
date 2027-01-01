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
        public readonly P3StateParams P3 = new();
    }

    #region P3

    [ScriptMethod(name: "———————— 《P3》 ————————",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P3_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P3_巴哈透明化",
        eventType: EventTypeEnum.Targetable, eventCondition: ["Targetable:True", "DataId:8168"],
        userControl: Debugging, suppress: 500)]
    public void P3_巴哈透明化(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3000) return;
        if (sa.GetById(ev.SourceId) is not { } obj) return;
        sa.AlphaModify(obj, 0.5f);
    }

    [ScriptMethod(name: "P3_记录巴哈姆特ID",
        eventType: EventTypeEnum.Targetable, eventCondition: ["Targetable:True", "DataId:8168"],
        userControl: Debugging, suppress: 500)]
    public void P3A_记录巴哈姆特ID(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3000) return;
        if (_ucob.P3.巴哈_ObjId != 0) return;
        _ucob.P3.巴哈_ObjId = ev.SourceId;
        _ucob.P3.获得阶段技能循环轴(_ucob.当前阶段);
    }
    
    [ScriptMethod(name: "P3_记录奈尔ID",
        eventType: EventTypeEnum.PlayActionTimeline, eventCondition: ["Id:7747", "SourceDataId:8161"],
        userControl: Debugging)]
    public void P3_记录奈尔ID(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 is not (3000 or 3010)) return;
        if (_ucob.P3.奈尔_ObjId != 0) return;
        _ucob.P3.奈尔_ObjId = ev.SourceId;
    }
    
    [ScriptMethod(name: "P3_记录双塔尼亚ID",
        eventType: EventTypeEnum.PlayActionTimeline, eventCondition: ["Id:7748", "SourceDataId:8159"],
        userControl: Debugging)]
    public void P3_记录双塔尼亚ID(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 is not (3000 or 3010)) return;
        if (_ucob.P3.双塔_ObjId != 0) return;
        _ucob.P3.双塔_ObjId = ev.SourceId;
    }

    [ScriptMethod(name: "P3_记录Boss位置与方位", 
        eventType: EventTypeEnum.PlayActionTimeline, 
        eventCondition: ["SourceDataId:regex:^(8161|8159|8168)$", "Id:regex:^(774[78])$"], 
        userControl: Debugging)]
    public void P3_记录Boss位置(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段.GetDecimalDigit(3) != 3) return;
        var spos = ev.SourcePosition;
        if (Vector3.Distance(spos, Center) < 18) return;
        var sdid = ev.SourceDataId();
        switch (sdid) {
            case 8161:
                _ucob.P3.奈尔_Pos = spos;
                _ucob.P3.奈尔方位 = spos.GetRadian(Center).RadianToRegion(8, isDiagDiv: true);
                _ucob.P3.奈尔记录阶段 = _ucob.当前阶段;
                sa.DebugMsg($"{_ucob.当前阶段} 更新奈尔方位 {_ucob.P3.奈尔方位} {_ucob.P3.奈尔_Pos.ToStr()}");
                break;
            case 8159:
                _ucob.P3.双塔_Pos = spos;
                _ucob.P3.双塔方位 = spos.GetRadian(Center).RadianToRegion(8, isDiagDiv: true);
                _ucob.P3.双塔记录阶段 = _ucob.当前阶段;
                sa.DebugMsg($"{_ucob.当前阶段} 更新双塔方位 {_ucob.P3.双塔方位} {_ucob.P3.双塔_Pos.ToStr()}");
                break;
            case 8168:
                _ucob.P3.巴哈_Pos = spos;
                _ucob.P3.巴哈方位 = spos.GetRadian(Center).RadianToRegion(8, isDiagDiv: true);
                _ucob.P3.巴哈记录阶段 = _ucob.当前阶段;
                sa.DebugMsg($"{_ucob.当前阶段} 更新巴哈方位 {_ucob.P3.巴哈方位} {_ucob.P3.巴哈_Pos.ToStr()} ");
                break;
        }
    }
    
    [ScriptMethod(name: "P3_巴哈本体技能判定",
        eventType: EventTypeEnum.ActionEffect, 
        eventCondition: ["ActionId:regex:^(994[012])$", "TargetIndex:1"],
        userControl: Debugging, suppress: 500)]
    public void P3_巴哈本体技能判定(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段.GetDecimalDigit(3) != 3) return;
        
        var actionId = ev.ActionId;
        switch (actionId)
        {
            case P3StateParams.吐息:
            {
                if (_ucob.P3.技能循环轴[_ucob.P3.技能序号] == BahamutSkills.三连吐息)
                {
                    _ucob.P3.三连吐息判定次数++;
                    sa.DebugMsg($"三连吐息判定次数 {_ucob.P3.三连吐息判定次数}");
                    if (_ucob.P3.三连吐息判定次数 < 3) return;
                    _ucob.P3.三连吐息判定次数 = 0;
                }
                sa.Method.RemoveDraw($"P3_{_ucob.当前阶段}_吐息.*");
                break;
            }
            case P3StateParams.十亿核爆:
                break;
            case P3StateParams.夷为平地:
                break;
        }
        _ucob.P3.增加技能序号();
        sa.DebugMsg($"当前技能序号：{_ucob.P3.技能序号} 阶段 {_ucob.当前阶段}");
    }

    private async void P3_吐息范围绘图(ScriptAccessory sa)
    {
        try
        {
            if (!await WaitUntilConditions(
                timeoutMs: 500,
                conditions:
                [
                    () => _ucob.P3.吐息已绘图技能序号 < _ucob.P3.技能序号,
                    () => _ucob.P3.技能循环轴[_ucob.P3.技能序号] is BahamutSkills.吐息 or BahamutSkills.三连吐息,
                    () => _ucob.P3.巴哈_ObjId != 0,
                ])) return;

            _ucob.P3.吐息已绘图技能序号 = _ucob.P3.技能序号;
            var color = new Vector4(0.3f, 1f, 1, 1f);
            var dp = sa.DrawFan(_ucob.P3.巴哈_ObjId, 0, 15000, 
                $"P3_{_ucob.当前阶段}_吐息范围", 90f.DegToRad(), 0, 30f, 0,
                color, draw: false);
            dp.SetOwnerTarget(false);
            sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Fan, dp);
        }
        catch (Exception e)
        {
            sa.DebugMsg($"出错 {e}");
        }
    }

    [ScriptMethod(name: "P3_吐息范围（开场）",
        eventType: EventTypeEnum.Targetable, eventCondition: ["Targetable:True", "DataId:8168"],
        userControl: true)]
    public void P3_吐息范围开场(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 >= 3100) return;
        P3_吐息范围绘图(sa);
    }

    [ScriptMethod(name: "P3_吐息范围（中段）",
        eventType: EventTypeEnum.ActionEffect, 
        eventCondition: ["ActionId:regex:^(994[0124])$", "TargetIndex:1"],
        userControl: true, suppress: 500)]
    public void P3_吐息范围中段(Event ev, ScriptAccessory sa)
    {
        // 吐息只会在吐息、风暴之翼、死刑、十亿核爆后
        if (_ucob.当前阶段 is > 3999 or < 3000) return;
        P3_吐息范围绘图(sa);
    }

    [ScriptMethod(name: "P3_旋风冲、月流冲、核爆冲", 
        eventType: EventTypeEnum.StartCasting, 
        eventCondition: ["ActionId:regex:^(9906|9923|9953)$"],
        userControl: true)]
    public void P3_旋风冲月流冲核爆冲(Event ev, ScriptAccessory sa)
    {
        const uint 双塔旋风冲 = 9906;
        const uint 奈尔月流冲 = 9923;
        const uint 巴哈核爆冲 = 9953;

        var color = new Vector4(0.3f, 1f, 1, 1f);
        
        var dpName = ev.ActionId switch
        {
            双塔旋风冲 => $"P3_{_ucob.当前阶段}_双塔旋风冲",
            奈尔月流冲 => $"P3_{_ucob.当前阶段}_奈尔月流冲",
            巴哈核爆冲 => $"P3_{_ucob.当前阶段}_巴哈核爆冲",
            _ => ""
        };

        sa.DrawRect(ev.SourceId, 0, 0, 4000, 
            dpName, 0, ev.ActionId == 巴哈核爆冲 ? 12 : 8, 45, color);
    }

    [ScriptMethod(name: "P3_旋风冲、月流冲、核爆冲删除", 
        eventType: EventTypeEnum.ActionEffect, 
        eventCondition: ["ActionId:regex:^(9906|9923|9953)$", "TargetIndex:1"],
        userControl: Debugging)]
    public void P3_旋风冲月流冲核爆冲删除(Event ev, ScriptAccessory sa)
    {
        const uint 双塔旋风冲 = 9906;
        const uint 奈尔月流冲 = 9923;
        const uint 巴哈核爆冲 = 9953;
        
        var dpName = ev.ActionId switch
        {
            双塔旋风冲 => @"P3_\d{4}_双塔旋风冲",
            奈尔月流冲 => @"P3_\d{4}_奈尔月流冲",
            巴哈核爆冲 => @"P3_\d{4}_巴哈核爆冲",
            _ => ""
        };
        sa.Method.RemoveDraw(dpName);
    }
    
    [ScriptMethod(name: "P3_接线加深",
        eventType: EventTypeEnum.Tether, eventCondition: ["Id:0004"],
        userControl: Debugging, suppress: 10000)]
    public void P3_接线加深(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 is not (3100 or 3300)) return;
        var color = new Vector4(1f, 1f, 0.1f, 1f);
        
        // 第一根
        var draw1 = sa.DrawLine(ev.SourceId, ev.TargetId, 0, 6000, 
            $"P3_{_ucob.当前阶段}_接线加深1", 0, 1f, 1f, color, byY: true, draw: false);
        sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Line, draw1, dp =>
        {
            for (int i = 0; i < sa.Data.PartyList.Count; i++)
            {
                var member = sa.Data.PartyList[i];
                if (sa.GetById(member) is not { } obj) continue;
                var tetherSourceList = sa.GetTetherSource((IBattleChara)obj, 0x0004);
                if (tetherSourceList.Count == 0) continue;
                if (tetherSourceList[0] != _ucob.P3.巴哈_ObjId) continue;
                dp.Owner = member;
                break;
            }
        });
        
        // 第二根
        var draw2 = sa.DrawLine(ev.SourceId, ev.TargetId, 0, 6000, 
            $"P3_{_ucob.当前阶段}_接线加深2", 0, 1f, 1f, color, byY: true, draw: false);
        sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Line, draw2, dp =>
        {
            for (int i = 0; i < sa.Data.PartyList.Count; i++)
            {
                var memberIndex = sa.Data.PartyList.Count - 1 - i;
                var member = sa.Data.PartyList[memberIndex];
                if (sa.GetById(member) is not { } obj) continue;
                var tetherSourceList = sa.GetTetherSource((IBattleChara)obj, 0x0004);
                if (tetherSourceList.Count == 0) continue;
                if (tetherSourceList[0] != _ucob.P3.巴哈_ObjId) continue;
                dp.Owner = member;
                break;
            }
        });
    }
    
    [ScriptMethod(name: "P3_大地摇动范围", 
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0028"],
        userControl: Debugging)]
    public void P3_大地摇动范围(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 is not (3100 or 3500)) return;
        var color = new Vector4(0.7f, 0.7f, 0.3f, _ucob.当前阶段 == 3500 ? 1f : 0.7f);
        sa.DrawFan(Center, ev.TargetId, 0, 5000, 
            $"P3_{_ucob.当前阶段}_大地摇动范围", 90f.DegToRad(), 0, 50f, 0, color);
    }
    
    [ScriptMethod(name: "P3_删除以太失控屏幕特效", 
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9905"],
        userControl: true, suppress: 500)]
    public void P3_删除以太失控屏幕特效(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段.GetDecimalDigit(3) != 3) return;
        if (sa.GetById(ev.SourceId) is not { } obj) return;
        sa.Redraw(obj);
    }
    
    [ScriptMethod(name: "P3_删除转阶段屏幕特效", 
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(995[456789])$"],
        userControl: true, suppress: 500)]
    public void P3_删除转阶段屏幕特效(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段.GetDecimalDigit(3) != 3) return;
        if (sa.GetById(ev.SourceId) is not { } obj) return;
        sa.Redraw(obj);
    }

    [ScriptMethod(name: "P3_删除十亿核爆屏幕特效", 
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9942"],
        userControl: true, suppress: 500)]
    public void P3_删除十亿核爆屏幕特效(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段.GetDecimalDigit(3) != 3) return;
        if (sa.GetById(ev.SourceId) is not { } obj) return;
        sa.Redraw(obj);
    }

    #endregion P3

    #region P3 Params

    private enum BahamutSkills
    {
        吐息,
        三连吐息,
        夷为平地,
        十亿核爆,
        无
    }

    private class P3StateParams
    {
        public ulong 巴哈_ObjId = 0;
        public ulong 奈尔_ObjId = 0;
        public ulong 双塔_ObjId = 0;
        public int 技能序号 = 0;
        public int 吐息已绘图技能序号 = -1;
        public List<BahamutSkills> 技能循环轴 = [BahamutSkills.吐息, BahamutSkills.夷为平地, BahamutSkills.无];
        public int 三连吐息判定次数 = 0;
        public Vector3 奈尔_Pos = Vector3.Zero;
        public Vector3 双塔_Pos = Vector3.Zero;
        public Vector3 巴哈_Pos = Vector3.Zero;
        internal const uint 风暴之翼 = 9943;
        internal const uint 吐息 = 9940;
        internal const uint 十亿核爆 = 9942;
        internal const uint 夷为平地 = 9941;
        public int 奈尔方位 = -1;
        public int 双塔方位 = -1;
        public int 巴哈方位 = -1;
        public int 奈尔记录阶段 = 0;
        public int 双塔记录阶段 = 0;
        public int 巴哈记录阶段 = 0;

        public void 获得阶段技能循环轴(int currentPhase)
        {
            // 根据输入的阶段返回技能循环轴
            技能循环轴 = currentPhase switch
            {
                3000 =>
                [
                    BahamutSkills.吐息, BahamutSkills.夷为平地, BahamutSkills.无
                ],
                3150 =>
                [
                    BahamutSkills.吐息, BahamutSkills.夷为平地, BahamutSkills.无
                ],
                3250 =>
                [
                    BahamutSkills.十亿核爆, BahamutSkills.三连吐息, BahamutSkills.无
                ],
                3350 =>
                [
                    BahamutSkills.十亿核爆, BahamutSkills.吐息, BahamutSkills.夷为平地, BahamutSkills.吐息, BahamutSkills.无
                ],
                3450 =>
                [
                    BahamutSkills.十亿核爆, BahamutSkills.三连吐息, BahamutSkills.无
                ],
                3550 =>
                [
                    BahamutSkills.十亿核爆, BahamutSkills.夷为平地, BahamutSkills.吐息, BahamutSkills.无
                ],
                _ => 
                [
                    BahamutSkills.吐息, BahamutSkills.夷为平地, BahamutSkills.无
                ],
            };
            技能序号 = 0;
            吐息已绘图技能序号 = -1;
        }

        public void 增加技能序号()
        {
            if (技能循环轴.Count == 0) return;
            技能序号 += 1;
        }

        public void 重置Boss方位()
        {
            奈尔方位 = -1;
            双塔方位 = -1;
            巴哈方位 = -1;
        }
    }

    #endregion P3 Params
}
