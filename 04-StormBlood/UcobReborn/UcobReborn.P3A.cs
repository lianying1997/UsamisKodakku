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
    #region P3A 进军的三重奏 3100-3150

    [ScriptMethod(name: "=============《P3A 进军的三重奏》=============",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P3A_进军的三重奏_分割线(Event ev, ScriptAccessory sa)
    {
    }
    
    [ScriptMethod(name: "P3A_进军阶段转换",
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9954"],
        userControl: Debugging)]
    public void P3A_进军阶段转换(Event ev, ScriptAccessory sa)
    {
        _ucob.当前阶段 = 3100;
        _ucob.P3.巴哈_ObjId = ev.SourceId;
        sa.Method.RemoveDraw(".*");
        _pd.Init("P3进军");
        _pd.AddPriorities([1, 2, 3, 4, 5, 6, 7, 8]);
        sa.DebugMsg($"{_ucob.当前阶段}");
    }

    [ScriptMethod(name: "P3A_百万核爆分散范围",
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9953"],
        userControl: true)]
    public void P3A_百万核爆分散范围(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3100) return;
        var color = new Vector4(0.3f, 1f, 1, 0.5f);
        for (int i = 0; i < sa.Data.PartyList.Count; i++)
            sa.DrawCircle(sa.Data.PartyList[i], 0, 4000, 
                $"P3A_{_ucob.当前阶段}_百万核爆分散范围{i}", 5f, color, byTime: true);
        sa.TextInfo("分散分散", destroyMs: 2000, isWarning: true);
        sa.TTS("分散分散");
    }

    [ScriptMethod(name: "P3A_旋风八方指路",
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9953"],
        userControl: true)]
    public async void P3A_旋风八方指路(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3100) return;
        
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _ucob.P3.巴哈记录阶段 == _ucob.当前阶段
            ])) return;
        
        var baseRad = _ucob.P3.巴哈方位 * 45f.DegToRad();
        var basePos = new Vector3(0, 0, 19.5f).RotateAndExtend(Center, baseRad);
        List<float> rotDeg = [48, -48, 76, -76, 104, -104, 132, -132];
        for (int i = 0; i < sa.Data.PartyList.Count; i++)
        {
            var color = i switch
            {
                0 or 1 => new Vector4(0.1f, 0.1f, 1, 1),
                2 or 3 => new Vector4(0.1f, 1f, 0.1f, 1),
                _ => new Vector4(1, 0.1f, 0.1f, 1),
            };
            sa.DrawLine(Center, 0, 0, 4000, $"P3A_{_ucob.当前阶段}_旋风八方指路_指引线{i}",
                baseRad + rotDeg[i].DegToRad(), 20f, 25f, color);
            
            if (!Debugging && sa.GetMyIndex() != i) continue;
            var member = sa.Data.PartyList[i];
            sa.DrawGuidance(member, basePos.RotateAndExtend(Center, rotDeg[i].DegToRad()), 
                0, 4000, $"P3A_{_ucob.当前阶段}_旋风八方指路{i}", sa.Data.DefaultSafeColor);
        }
    }

    [ScriptMethod(name: "P3A_旋风后指引线",
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9948"],
        userControl: true, suppress: 500)]
    public void P3A_旋风后指引线(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3100) return;
        var baseRad = _ucob.P3.巴哈方位 * 45f.DegToRad();
        List<float> rotDeg = [0, 90f, -90f, 180f, 90f, -90f];
        
        for (int i = 0; i < 6; i++)
        {
            var startPos = i is 1 or 2
                ? new Vector3(0, 0, 10).RotateAndExtend(Center, baseRad + rotDeg[i].DegToRad())
                : Center;
            var length = i is 0 or 3 ? 25 : 10;
            var dp = sa.DrawLine(startPos, 0, 0, 5000, $"P3A_{_ucob.当前阶段}_旋风后指引线{i}", 
                baseRad + rotDeg[i].DegToRad(), 20f, length, sa.Data.DefaultSafeColor, draw: false);
            dp.Color = i switch
            {
                0 => new Vector4(1, 0.1f, 0.1f, 1),
                1 or 2 => new Vector4(0.1f, 1f, 0.1f, 1),
                3 => new Vector4(0.1f, 1f, 1f, 1),
                4 or 5 => new Vector4(0.1f, 0.1f, 1f, 1),
            };
            sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Line, dp);
        }

        var towerPos = new Vector3(0, 0, -6).RotateAndExtend(Center, baseRad);
        if (!SpecialMode) return;
        sa.DrawOmen(towerPos, 453, 0, 5000, new(4, 8, 4));
    }

    [ScriptMethod(name: "P3A_进军机制点名收集",
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:regex:^(002[78])$"],
        userControl: Debugging)]
    public void P3A_进军机制点名收集(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3100) return;
        lock (_stateLock)
        {
            var iconId = ev.Id0();
            var priVal = iconId switch
            {
                0x0027 => 10, // 分摊
                0x0028 => 20, // 大地摇动
                _ => 0
            };
            var tidx = sa.GetPlayerIdIndex((uint)ev.TargetId);
            if (!sa.IsValidPartyIndex(tidx)) return;
            _pd.AddPriority(tidx, priVal);
            _pd.AddActionCount();
            sa.DebugMsg($"{sa.GetPlayerJobByIndex(tidx)} 被点名 {(priVal == 10 ? "分摊" : "大地摇动")}", priVal + _pd.ActionCount);
            if (_pd.ActionCount != 6) return;
            sa.DebugMsg($"进军机制点名收集完毕", 30);
        }
    }

    [ScriptMethod(name: "P3A_旋风后指路",
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:regex:^(002[78])$"],
        userControl: true, suppress: 500)]
    public async void P3A_旋风后指路(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3100) return;
        if (!await WaitUntilConditions(
            timeoutMs: 4000,
            conditions:
            [
                () => _pd.ActionCount == 6,
            ])) return;
        for (int i = 0; i < sa.Data.PartyList.Count; i++)
        {
            // 降序排列
            // 0 1 2 大地摇动 北、东、西
            // 3 4 5 南分摊
            // 6 7 东、西接线
            var pdEntry = _pd.GetEntryAtRank(i, true);
            if (!Debugging && sa.GetMyIndex() != pdEntry.Key) continue;
            var member = sa.Data.PartyList[pdEntry.Key];
            处理进军指路(sa, member, i);
        }
    }

    private void 处理进军指路(ScriptAccessory sa, ulong member, int pdIndex)
    {
        switch (pdIndex)
        {
            case 0 or 1 or 2:
                var rotRad1 = pdIndex switch
                {
                    0 => 0,
                    1 => -90f.DegToRad(),
                    2 => 90f.DegToRad()
                };
                var tPos1 = new Vector3(0, 0, 20f).RotateAndExtend(Center, rotRad1 + _ucob.P3.巴哈方位 * 45f.DegToRad());
                sa.DrawGuidance(member, tPos1, 0, 5000, $"P3A_{_ucob.当前阶段}_进击指路{pdIndex}_大地摇动", sa.Data.DefaultSafeColor);
                break;
            case 3 or 4 or 5:
                var tPos2 = new Vector3(0, 0, -6f).RotateAndExtend(Center, _ucob.P3.巴哈方位 * 45f.DegToRad());
                sa.DrawGuidance(member, tPos2, 0, 5000, $"P3A_{_ucob.当前阶段}_进击指路{pdIndex}_分摊", sa.Data.DefaultSafeColor);
                break;
            case 6 or 7:
                var rotRad3 = pdIndex switch
                {
                    6 => -90f.DegToRad(),
                    7 => 90f.DegToRad(),
                };
                var tPos3 = new Vector3(0, 0, 5f).RotateAndExtend(Center, rotRad3 + _ucob.P3.巴哈方位 * 45f.DegToRad());
                sa.DrawGuidance(member, tPos3, 0, 5000, $"P3A_{_ucob.当前阶段}_进击指路{pdIndex}_接线", sa.Data.DefaultSafeColor);
                break;
        }
    }

    [ScriptMethod(name: "P3A_接线死刑范围",
        eventType: EventTypeEnum.Tether, eventCondition: ["Id:0004"],
        userControl: Debugging, suppress: 10000)]
    public void P3A_接线死刑范围(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3100) return;
        var color = sa.Data.DefaultDangerColor;
        
        // 只有线在坦克身上才显示范围
        var draw1 = sa.DrawCircle(ev.TargetId, 0, 6000, 
            $"P3A_{_ucob.当前阶段}_接线死刑范围1", 5f, color, draw: false);
        sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Circle, draw1, dp =>
        {
            for (int i = 0; i < sa.Data.PartyList.Count; i++)
            {
                var member = sa.Data.PartyList[i];
                if (sa.GetById(member) is not { } obj) continue;
                var tetherSourceList = sa.GetTetherSource((IBattleChara)obj, 0x0004);
                if (tetherSourceList.Count == 0) continue;
                if (tetherSourceList[0] != _ucob.P3.巴哈_ObjId) continue;
                dp.Owner = member;
                dp.Color = dp.Color.WithW(i <= 1 ? 1 : 0);
                break;
            }
        });
        
        var draw2 = sa.DrawCircle(ev.TargetId, 0, 6000, 
            $"P3A_{_ucob.当前阶段}_接线死刑范围2", 5f, color, draw: false);
        sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Circle, draw2, dp =>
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
                dp.Color = dp.Color.WithW(memberIndex <= 1 ? 1 : 0);
                break;
            }
        });
    }
    
    [ScriptMethod(name: "P3A_转阶段与刷新技能",
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9944"],
        userControl: Debugging, suppress: 500)]
    public void P3A_转阶段与刷新技能(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3100) return;
        sa.Method.RemoveDraw(@".*_3100.*");
        
        _ucob.当前阶段 = 3150;
        _ucob.P3.获得阶段技能循环轴(_ucob.当前阶段);
        sa.DebugMsg($"{_ucob.当前阶段}");
    }

    #endregion P3A 进军的三重奏 3100-3150
}
