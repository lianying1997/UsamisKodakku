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
        public readonly P3FStateParams P3F = new();
    }

    #region P3F 群龙的八重奏 3600

    [ScriptMethod(name: "=============《P3F 群龙的八重奏》=============",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P3F_群龙的八重奏_分割线(Event ev, ScriptAccessory sa)
    {
    }

    
    [ScriptMethod(name: "P3F_群龙阶段转换",
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9959"],
        userControl: Debugging)]
    public void P3F_群龙阶段转换(Event ev, ScriptAccessory sa)
    {
        _ucob.当前阶段 = 3600;
        _pd.Init($"P3群龙");
        sa.DebugMsg($"{_ucob.当前阶段}");
        sa.Method.RemoveDraw(@".*_3550.*");
    }

    [ScriptMethod(name: "P3F_群龙指路准备",
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9959"],
        userControl: true)]
    public void P3F_群龙指路准备(Event ev, ScriptAccessory sa)
    {
        sa.DrawGuidance(Center, 0, 4000, $"P3F_{_ucob.当前阶段}_群龙指路场中", sa.Data.DefaultSafeColor);
    }
    
    [ScriptMethod(name: "P3F_群龙跑圈指路", 
        eventType: EventTypeEnum.SetObjPos, eventCondition: ["SourceDataId:8168"],
        userControl: true, suppress: 500)]
    public async void P3F_群龙跑圈指路(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3600) return;
        
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _ucob.P3.奈尔记录阶段 == 3600,
                () => _ucob.P3.巴哈记录阶段 == 3600,
                () => _ucob.P3.双塔记录阶段 == 3600,
            ])) return;
        
        var err = _ucob.P3F.求解群龙起跑方位与方向(_ucob.P3);
        if (err != 0) return;

        var rad1 = _ucob.P3F.群龙起跑方位与方向[0] * 45f.DegToRad();
        var rad2 = rad1 + _ucob.P3F.群龙起跑方位与方向[1] * 45f.DegToRad();

        var tPos1 = new Vector3(0, 0, 22).RotateAndExtend(Center, rad1);
        var tPos2 = new Vector3(0, 0, 22).RotateAndExtend(Center, rad2);
        
        sa.DrawGuidance(tPos1, 0, 5000, $"P3F_{_ucob.当前阶段}_群龙跑圈指路_起跑点准备", sa.Data.DefaultDangerColor);
        sa.DrawGuidance(tPos1, tPos2, 5000, 4000, $"P3F_{_ucob.当前阶段}_群龙跑圈指路_起跑点", sa.Data.DefaultDangerColor);
        
        sa.DrawGuidance(tPos1, 5000, 5500, $"P3F_{_ucob.当前阶段}_群龙跑圈指路_起跑点", sa.Data.DefaultSafeColor);
        sa.DrawGuidance(tPos1, tPos2, 5000, 5500, $"P3F_{_ucob.当前阶段}_群龙跑圈指路_起跑点", sa.Data.DefaultDangerColor);
        
        sa.DrawGuidance(tPos2, 10500, 2000, $"P3F_{_ucob.当前阶段}_群龙跑圈指路_开跑", sa.Data.DefaultSafeColor);
    }

    [ScriptMethod(name: "P3F_群龙起跑提示",
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0077"],
        userControl: true)]
    public void P3F_群龙起跑提示(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3600) return;
        var dirStr = _ucob.P3F.群龙起跑方位与方向[1] == 1 ? "左" : "右";
        sa.TextInfo($"等待奈尔冲锋后，面向场外向【{dirStr}】跑", destroyMs: 4000);
        sa.TTS($"即将向{dirStr}跑");
        if (!SpecialMode) return;
        sa.DrawCountDown(sa.Data.Me, 500);
    }
    
    [ScriptMethod(name: "P3F_群龙点名记录", 
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:regex:^(0077|0029|0014)$"], 
        userControl: Debugging)]
    public void P3F_群龙点名记录(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3600) return;
        lock (_stateLock)
        {
            if (_pd.ActionCount >= 7) return;
            var tidx = sa.GetPlayerIdIndex((uint)ev.TargetId);
            if (!sa.IsValidPartyIndex(tidx)) return;
            _pd.AddPriority(tidx, 10);
            _pd.AddActionCount();
        }
    }
    
    [ScriptMethod(name: "P3F_回中提示与引导双塔指路", 
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:regex:^(0029)$"], 
        userControl: true)]
    public async void P3F_回中提示与引导双塔指路(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3600) return;
        
        if (!await WaitUntilConditions(
            timeoutMs: 500,
            conditions:
            [
                () => _pd.ActionCount == 7,
            ])) return;
        
        var tidx = _pd.GetEntryAtRank(0).Key;
        var myIndex = sa.GetMyIndex();

        if (myIndex != tidx)
            sa.DrawGuidance(Center, 0, 5000, $"P3F_{_ucob.当前阶段}_回中提示", sa.Data.DefaultSafeColor);

        if (Debugging || myIndex == tidx)
        {
            var member = sa.Data.PartyList[tidx];
            if (sa.GetById(member) is not { } obj) return;
            var tPos1 = new Vector3(0, 0, 22).RotateAndExtend(Center, (_ucob.P3.双塔方位 * 45f + 13f).DegToRad() );
            var tPos2 = new Vector3(0, 0, 22).RotateAndExtend(Center, (_ucob.P3.双塔方位 * 45f - 13f).DegToRad() );
            var draw = sa.DrawGuidance(member, 0, 0, 9000, $"P3F_{_ucob.当前阶段}_双塔引导指路", sa.Data.DefaultSafeColor,
                draw: false);
            sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Displacement, draw, dp =>
            {
                if (!obj.IsValid()) return;
                var distanceTo1 = Vector3.Distance(obj.Position, tPos1);
                var distanceTo2 = Vector3.Distance(obj.Position, tPos2);
                dp.TargetPosition = distanceTo1 < distanceTo2 ? tPos1 : tPos2;
            });
        }
    }

    [ScriptMethod(name: "P3F_分摊点名记录",
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0027"],
        userControl: true)]
    public void P3F_分摊点名记录(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3600) return;
        lock (_stateLock)
        {
            if (_pd.ActionCount >= 11) return;
            var tidx = sa.GetPlayerIdIndex((uint)ev.TargetId);
            if (!sa.IsValidPartyIndex(tidx)) return;
            _pd.AddPriority(tidx, 100);
            _pd.AddActionCount();
        }
    }
    
    [ScriptMethod(name: "P3F_踩塔搭档连线",
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0027"],
        userControl: true, suppress: 500)]
    public async void P3F_踩塔搭档连线(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3600) return;
        
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _pd.ActionCount == 11,
            ])) return;
        
        var color = new Vector4(1, 1, 0, 1);

        List<int> pidx = _pd.SelectLowestEntries(4).Select(x => x.Key).ToList();
        
        if (!Debugging && !pidx.Contains(sa.GetMyIndex())) return;
        for (int i = 0; i < 4; i++)
        {
            var draw = sa.DrawConnection(sa.Data.PartyList[pidx[i]], sa.Data.PartyList[pidx[(i + 1) % 4]], 0, 7000,
                $"P3F_{_ucob.当前阶段}_踩塔搭档连线{i}", color, draw: false);
            var i1 = i;
            sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Line, draw, dp =>
            {
                List<int> tempPidx = pidx
                    .Select(x => new { Index = x, Member = sa.GetById(sa.Data.PartyList[x]) })
                    .Where(x => x.Member != null)
                    .OrderBy(x => x.Member.Position.GetRadian(Center))
                    .Select(x => x.Index)
                    .ToList();
                if (tempPidx.Count != pidx.Count) return;
                dp.Owner = sa.Data.PartyList[tempPidx[i1]];
                dp.TargetObject = sa.Data.PartyList[tempPidx[(i1 + 1) % tempPidx.Count]];
            });
        }
    }

    [ScriptMethod(name: "P3F_踩塔与躲避提示",
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0027"],
        userControl: true, suppress: 500)]
    public async void P3F_踩塔与躲避提示(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3600) return;

        if (!await WaitUntilConditions(
            conditions:
            [
                () => _pd.ActionCount == 11,
            ])) return;

        var myIndex = sa.GetMyIndex();
        var priVal = _pd[myIndex];
        if (priVal >= 100 && myIndex <= 1)
        {
            sa.TextInfo("带着分摊踩塔");
            sa.TTS("带着分摊踩塔");
        }
        else if (priVal >= 100)
        {
            sa.TextInfo("避开塔");
            sa.TTS("避开塔");
        }
        else
        {
            sa.TextInfo("踩塔");
            sa.TTS("踩塔");
        }
    }
    
    // [ScriptMethod(name: "P3F_踩塔判定倒计时",
    //     eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9951"],
    //     userControl: true)]
    // public void P3F_踩塔判定倒计时(Event ev, ScriptAccessory sa)
    // {
    //     if (_ucob.当前阶段 != 3600) return;
    //     if (!SpecialMode) return;
    //     lock (_stateLock)
    //     {
    //         _ucob.P3F.塔头标偏移++;
    //         sa.DrawCountDown(ev.SourcePosition, 3000, iconScale: 1f, objIdBias: _ucob.P3F.塔头标偏移);
    //     }
    //     
    // }

    [ScriptMethod(name: "P3F_删除绘图与转阶段",
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(9906)$", "TargetIndex:1"],
        userControl: Debugging)]
    public void P3F_删除绘图与转阶段(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3600) return;
        _ucob.当前阶段 = 4000;
        sa.Method.RemoveDraw($".*");
        _pd.Init($"P4黑球");
        sa.DebugMsg($"{_ucob.当前阶段}");
    }

    #endregion P3F 群龙的八重奏 3600

    #region P3F Params

    private class P3FStateParams
    {
        public int[] 群龙起跑方位与方向 = [-1, -1];
        public uint 塔头标偏移 = 0;

        public int 求解群龙起跑方位与方向(P3StateParams p3)
        {
            // 根据巴哈位置、奈尔位置寻找该机制的起跑方位与跑动方向。
            // 最终赋值给 群龙起跑方位与方向。其中，index 0 代表起跑方位，index 1 的值代表方向
            // 若 index 1 为 -1，则顺时针跑动；为 1，则逆时针跑动

            // 规则如下：
            // 1. 巴哈方位若为正点（0,2,4,6，即正东南西北），逆时针跑；若为斜点，顺时针跑
            // 2. 若巴哈方位正对面（+4）不是奈尔，则起跑点在巴哈方位正对面
            // 3. 若巴哈方位正对面是奈尔，则起跑点基于奈尔方位，往跑动方向顺延 1。
            群龙起跑方位与方向 = [-1, -1];

            if (p3.巴哈方位 is < 0 or > 7 || p3.奈尔方位 is < 0 or > 7)
                return -1;

            var runDirection = p3.巴哈方位 % 2 == 0 ? 1 : -1;
            var oppositeBahamut = (p3.巴哈方位 + 4) % 8;
            var startDirection = oppositeBahamut != p3.奈尔方位
                ? oppositeBahamut
                : (p3.奈尔方位 + runDirection + 8) % 8;

            群龙起跑方位与方向 = [startDirection, runDirection];
            return 0;
        }
    }

    #endregion P3F Params
}
