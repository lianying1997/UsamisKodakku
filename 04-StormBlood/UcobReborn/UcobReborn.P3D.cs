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
        public readonly P3DStateParams P3D = new();
    }

    #region P3D 天地的三重奏 3400-3450

    [ScriptMethod(name: "=============《P3D 天地的三重奏》=============",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P3D_天地的三重奏_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P3D_天地阶段转换",
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9957"],
        userControl: Debugging)]
    public void P3D_天地阶段转换(Event ev, ScriptAccessory sa)
    {
        _ucob.当前阶段 = 3400;
        sa.DebugMsg($"{_ucob.当前阶段}");
    }

    [ScriptMethod(name: "P3D_天地指路准备",
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9957"],
        userControl: true)]
    public void P3D_天地指路准备(Event ev, ScriptAccessory sa)
    {
        sa.DrawGuidance(Center, 0, 4000, $"P3D_{_ucob.当前阶段}_天地指路场中", sa.Data.DefaultSafeColor);
        sa.TextInfo("场中引导俯冲，然后出发", delayMs: 3500);
    }
    
    [ScriptMethod(name: "P3D_天地旋风指路", 
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9906"],
        userControl: true)]
    public async void P3D_天地旋风指路(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3400) return;
        
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _ucob.P3.巴哈记录阶段 == _ucob.当前阶段,
                () => _ucob.P3.双塔记录阶段 == _ucob.当前阶段,
                () => _ucob.P3.奈尔记录阶段 == _ucob.当前阶段,
            ])) return;
        
        var err = _ucob.P3D.求解天地旋风方位(_ucob.P3);
        if (err != 0) return;

        for (int i = 0; i < sa.Data.PartyList.Count; i++)
        {
            if (!Debugging && sa.GetMyIndex() != i) continue;
            var region = _ucob.P3D.天地旋风方位[i];
            if (region < 0) continue;

            var tPos = new Vector3(0, 0, 20).RotateAndExtend(Center, 45f.DegToRad() * region);
            sa.DrawGuidance(sa.Data.PartyList[i], tPos, 0, 3700, 
                $"P3D_{_ucob.当前阶段}_天地旋风指路{i}", sa.Data.DefaultSafeColor);
        }
    }
    
    [ScriptMethod(name: "P3D_天地塔方位收集", 
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9951"], 
        userControl: Debugging)]
    public void P3D_天地塔方位收集(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3400) return;
        lock (_stateLock)
        {
            var spos = ev.SourcePosition;
            var towerRegion = spos.GetRadian(Center).RadianToRegion(16, isDiagDiv: true);
            _ucob.P3D.天地塔方位.Add(towerRegion);
        }
    }
    
    [ScriptMethod(name: "P3D_天地塔指路", 
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9951"], 
        userControl: true, suppress: 1000)]
    public async void P3D_天地塔指路(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3400) return;
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _ucob.P3D.天地塔方位.Count == 8
            ])) return;
        
        var err = _ucob.P3D.求解天地踩塔方位(_ucob.P3);
        if (err != 0) return;
        
        for (int i = 0; i < sa.Data.PartyList.Count; i++)
        {
            if (!Debugging && sa.GetMyIndex() != i) continue;
            var region = _ucob.P3D.天地踩塔方位[i];
            if (region < 0) continue;

            var tPos = new Vector3(0, 0, 10).RotateAndExtend(Center, 22.5f.DegToRad() * region);
            sa.DrawGuidance(sa.Data.PartyList[i], tPos, 0, 6500, 
                $"P3D_{_ucob.当前阶段}_天地踩塔指路{i}_击退位置", sa.Data.DefaultSafeColor);
            sa.DrawLine(Center, 0, 0, 6500, 
                $"P3D_{_ucob.当前阶段}_天地踩塔指路{i}_指引线", tPos.GetRadian(Center), 20f, 25f,
                sa.Data.DefaultSafeColor);
            
            if (!SpecialMode) continue;
            sa.DrawCountDown(sa.Data.PartyList[i], 50);
        }
    }
    
    [ScriptMethod(name: "P3D_中心塔击退", 
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9911"],
        userControl: true)]
    public void P3D_中心塔击退(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3400) return;
        var color = new Vector4(0.4f, 1, 1, 1.5f);
        
        var dp = sa.DrawRect(Center, 0, 5000, 
            $"P3D_{_ucob.当前阶段}_诸神黄昏即死区", 0, 9, 7, color, draw: false);
        sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Straight, dp);
        
        sa.DrawKnockBack(Center, 0, 5000, 
            $"P3D_{_ucob.当前阶段}_天崩地裂击退", 
            1.5f, 12f, sa.Data.DefaultDangerColor.WithW(2f));
    }
    
    [ScriptMethod(name: "P3D_转阶段与刷新技能", 
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0075"],
        userControl: Debugging)]
    public void P3D_转阶段与刷新技能(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3400) return;
        _ucob.当前阶段 = 3450;
        _ucob.P3.获得阶段技能循环轴(_ucob.当前阶段);
        sa.DebugMsg($"{_ucob.当前阶段}");
    }

    #endregion P3D 天地的三重奏 3400-3450

    #region P3D Params

    private class P3DStateParams
    {
        public int[] 天地旋风方位 = [-1, -1, -1, -1, -1, -1, -1, -1];
        public List<int> 天地塔方位 = [];
        public int[] 天地踩塔方位 = [-1, -1, -1, -1, -1, -1, -1, -1];

        public void 天地参数重置()
        {
            天地旋风方位 = [-1, -1, -1, -1, -1, -1, -1, -1];
            天地塔方位 = [];
            天地踩塔方位 = [-1, -1, -1, -1, -1, -1, -1, -1];
        }

        public int 求解天地旋风方位(P3StateParams p3)
        {
            // MT, H1 固定去基准方位逆时针 90 度（即，基准方位+2）
            // D2, D4 固定去基准方位顺时针 90 度（即，基准方位-2）
            // ST, H2 固定去奈尔方位
            // D1, D3 固定去奈尔方位对面（即，奈尔方位+4）

            天地旋风方位 = [-1, -1, -1, -1, -1, -1, -1, -1];
            int[] bossDirections = [p3.巴哈方位, p3.奈尔方位, p3.双塔方位];

            if (bossDirections.Any(direction => direction is < 0 or > 7) ||
                bossDirections.Distinct().Count() != bossDirections.Length)
                return -1;

            var bossDirectionSet = new HashSet<int>(bossDirections);
            var baseDirection = -1;
            for (var idx = 0; idx < bossDirections.Length; idx++)
            {
                var candidate = bossDirections[idx];
                if (!bossDirectionSet.Contains((candidate + 7) % 8) ||
                    !bossDirectionSet.Contains((candidate + 1) % 8))
                    continue;

                baseDirection = candidate;
                break;
            }
            if (baseDirection == -1) return -1;

            var 基准逆 = (baseDirection + 2) % 8;
            var 基准顺 = (baseDirection + 6) % 8;
            var 奈尔对面 = (p3.奈尔方位 + 4) % 8;
            天地旋风方位 =
            [
                基准逆, p3.奈尔方位, 基准逆, p3.奈尔方位,
                奈尔对面, 基准顺, 奈尔对面, 基准顺
            ];
            return 0;
        }

        public int 求解天地踩塔方位(P3StateParams p3)
        {
            // 以奈尔方位为基准方位，
            // 从基准方位开始逆时针遇到的塔，踩塔的分别是：ST MT H1 D1 D3 D4 D2 H2
            天地踩塔方位 = [-1, -1, -1, -1, -1, -1, -1, -1];

            if (p3.奈尔方位 is < 0 or > 7 ||
                天地塔方位.Count != 8 ||
                天地塔方位.Any(direction => direction is < 0 or > 15))
                return -1;

            var towerDirectionSet = new HashSet<int>(天地塔方位);
            if (towerDirectionSet.Count != 天地塔方位.Count) return -1;

            var baseDirection = p3.奈尔方位 * 2 + 1;
            int[] playerOrder = [0, 2, 4, 6, 7, 5, 3, 1];
            var towerIdx = 0;
            for (var offset = 0; offset < 16 && towerIdx < playerOrder.Length; offset++)
            {
                var towerDirection = (baseDirection + offset) % 16;
                if (!towerDirectionSet.Contains(towerDirection)) continue;

                天地踩塔方位[playerOrder[towerIdx]] = towerDirection;
                towerIdx++;
            }
            return 0;
        }
    }

    #endregion P3D Params
}
