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
        public readonly P2CStateParams P2C = new();
    }

    #region P2C 小龙俯冲 2010
    
    [ScriptMethod(name: "=============《P2C 小龙俯冲》=============",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P2C_小龙俯冲_分割线(Event ev, ScriptAccessory sa)
    {
    }
    
    [ScriptMethod(name: "P2C_小龙方位记录", 
        eventType: EventTypeEnum.AddCombatant, eventCondition: ["DataId:regex:^(816[34567])$"], 
        userControl: Debugging)]
    public void P2C_小龙方位记录(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 is not (2002 or 2010)) return;
        lock (_stateLock)
        {
            var spos = ev.SourcePosition;
            // 以A为0，顺时针增加
            var region = spos.GetRadian(Center).RadianToRegion(8, 4, isDiagDiv: true, isCw: true);
            _ucob.P2C.小龙列表.Add(new OuterDragon { ObjectId = ev.SourceId, Region = region });
            
            if (_ucob.P2C.小龙列表.Count < 5) return;
            _ucob.P2C.小龙列表 = _ucob.P2C.小龙列表.OrderBy(x => x.Region).ToList();
            _ucob.P2C.获得小龙俯冲引导点();
            sa.DebugMsg($"小龙方位 {string.Join(", ", _ucob.P2C.小龙列表.Select(x => x.Region))}\n" +
                        $"引导点 {string.Join(", ", _ucob.P2C.小龙俯冲引导点.Select(x => x))}");
        }
    }

    [ScriptMethod(name: "P2C_小龙俯冲序号增加",
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0014"],
        userControl: Debugging)]
    public void P2C_小龙俯冲序号增加(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 2010) return;
        var tIdx = sa.GetPlayerIdIndex((uint)ev.TargetId);
        if (!sa.IsValidPartyIndex(tIdx)) return;
        _ucob.P2C.小龙点名轮数++;
        _ucob.P2C.小龙俯冲引导玩家.Add(tIdx);
        sa.DebugMsg($"小龙点名第 {_ucob.P2C.小龙点名轮数} 轮点 {sa.GetPlayerJobByIndex(tIdx)}", order: 0);
    }

    [ScriptMethod(name: "P2C_小龙俯冲返回提示",
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(993[12345])$"],
        userControl: true, suppress: 500)]
    public async void P2C_小龙俯冲返回提示(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 2010) return;
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _ucob.P2C.小龙点名轮数 > _ucob.P2C.小龙返回已处理轮数,
            ])) return;
        
        var round = _ucob.P2C.小龙返回已处理轮数 + 1;
        if (round > _ucob.P2C.小龙点名轮数) return;
        _ucob.P2C.小龙返回已处理轮数 = round;

        var tIdx = _ucob.P2C.小龙俯冲引导玩家[round - 1];
        if (tIdx != sa.GetMyIndex()) return;
        sa.TextInfo("快回去！", destroyMs: 2000, isWarning: true);
        sa.TTS("快回去");
    }

    [ScriptMethod(name: "P2C_小龙俯冲引导时范围",
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0014"],
        userControl: true)]
    public async void P2C_小龙俯冲引导时范围(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 2010) return;
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _ucob.P2C.小龙点名轮数 > _ucob.P2C.小龙范围已处理轮数,
            ])) return;

        var round = _ucob.P2C.小龙范围已处理轮数 + 1;
        if (round > _ucob.P2C.小龙点名轮数) return;
        _ucob.P2C.小龙范围已处理轮数 = round;
        
        var tid = ev.TargetId;
        if (!Debugging && tid != sa.Data.Me) return;
        
        var color = new Vector4(0.4f, 1, 1, 0.5f);
        switch (round)
        {
            case 1:
                sa.DrawRect(_ucob.P2C.小龙列表[0].ObjectId, tid, 
                    0, 7300, $"P2C_{_ucob.当前阶段}_小龙俯冲引导时范围_{_ucob.P2C.小龙列表[0].ObjectId}", 0, 20, 45, color);
                sa.DrawRect(_ucob.P2C.小龙列表[1].ObjectId, tid, 
                    0, 7300, $"P2C_{_ucob.当前阶段}_小龙俯冲引导时范围_{_ucob.P2C.小龙列表[1].ObjectId}", 0, 20, 45, color);
                break;
            case 2:
                sa.DrawRect(_ucob.P2C.小龙列表[2].ObjectId, tid, 
                    0, 7300, $"P2C_{_ucob.当前阶段}_小龙俯冲引导时范围_{_ucob.P2C.小龙列表[2].ObjectId}", 0, 20, 45, color);
                break;
            case 3:
                sa.DrawRect(_ucob.P2C.小龙列表[3].ObjectId, tid, 
                    0, 7300, $"P2C_{_ucob.当前阶段}_小龙俯冲引导时范围_{_ucob.P2C.小龙列表[3].ObjectId}", 0, 20, 45, color);
                sa.DrawRect(_ucob.P2C.小龙列表[4].ObjectId, tid, 
                    0, 7300, $"P2C_{_ucob.当前阶段}_小龙俯冲引导时范围_{_ucob.P2C.小龙列表[4].ObjectId}", 0, 20, 45, color);
                break;
            default:
                return;
        }
    }

    [ScriptMethod(name: "P2C_小龙俯冲引导位置指路",
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0014"],
        userControl: true)]
    public async void P2C_小龙俯冲引导位置指路(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 2010) return;
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _ucob.P2C.小龙点名轮数 > _ucob.P2C.小龙指路已处理轮数,
            ])) return;

        var round = _ucob.P2C.小龙指路已处理轮数 + 1;
        if (round > _ucob.P2C.小龙点名轮数) return;
        _ucob.P2C.小龙指路已处理轮数 = round;
        
        var tid = ev.TargetId;
        if (!Debugging && tid != sa.Data.Me) return;
        
        var guideIndex = round - 1;
        if (guideIndex < 0 || guideIndex >= _ucob.P2C.小龙俯冲引导点.Count) return;
        var guideRegion = _ucob.P2C.小龙俯冲引导点[guideIndex];

        sa.DebugMsg($"{sa.GetPlayerJobById((uint)tid)} 去方位 {guideRegion} 引导第 {round} 轮", order: 1);
        var tPos = new Vector3(0, 0, -20).RotateAndExtend(Center, -30f.DegToRad() * guideRegion);
        // 利用 ObjId 方便删除指路，正好 [1, 2, 3] 是三轮中的其中一条。
        var dragonObjId = _ucob.P2C.小龙列表[round].ObjectId;
        sa.DrawGuidance(tid, tPos, 0, 6000, $"P2C_{_ucob.当前阶段}_小龙俯冲引导位置指路_{dragonObjId}", sa.Data.DefaultSafeColor);
        if (!SpecialMode) return;
        sa.DrawCountDown(tPos, 2300, objIdBias: (uint)round);
    }

    #endregion P2C 小龙俯冲 2010

    #region P2C Params

    private class OuterDragon
    {
        public ulong ObjectId { get; set; }
        public int Region { get; set; }
    }

    private class P2CStateParams
    {
        public List<OuterDragon> 小龙列表 = [];
        public int 小龙点名轮数 = 0;
        public int 小龙范围已处理轮数 = 0;
        public int 小龙指路已处理轮数 = 0;
        public int 小龙返回已处理轮数 = 0;
        public List<int> 小龙俯冲引导点 = [];
        public List<int> 小龙俯冲引导玩家 = [];

        public void 小龙俯冲参数重置()
        {
            小龙点名轮数 = 0;
            小龙范围已处理轮数 = 0;
            小龙指路已处理轮数 = 0;
            小龙返回已处理轮数 = 0;
            小龙俯冲引导点.Clear();
            小龙俯冲引导玩家.Clear();
        }

        public void 获得小龙俯冲引导点()
        {
            if (小龙列表.Count == 0) return;
            List<int> dragonRegionList = 小龙列表.Select(t => t.Region).ToList();
            小龙俯冲引导点 = dragonRegionList switch
            {
                [0, 1, 2, 3, 4] => [11, 5, 7],
                [0, 1, 2, 3, 5] => [11, 5, 7],
                [0, 1, 2, 3, 6] => [11, 5, 7],
                [0, 1, 2, 3, 7] => [11, 5, 8],
                [0, 1, 2, 4, 5] => [2, 5, 8],
                [0, 1, 2, 4, 6] => [11, 5, 8],
                [0, 1, 2, 4, 7] => [2, 5, 8],
                [0, 1, 2, 5, 6] => [2, 5, 10],
                [0, 1, 2, 5, 7] => [11, 5, 8],
                [0, 1, 2, 6, 7] => [2, 5, 8],
                [0, 1, 3, 4, 5] => [2, 6, 9],
                [0, 1, 3, 4, 6] => [11, 3, 8],
                [0, 1, 3, 4, 7] => [2, 6, 8],
                [0, 1, 3, 5, 6] => [2, 6, 10],
                [0, 1, 3, 5, 7] => [2, 6, 9],
                [0, 1, 3, 6, 7] => [11, 3, 8],
                [0, 1, 4, 5, 6] => [2, 5, 10],
                [0, 1, 4, 5, 7] => [2, 5, 10],
                [0, 1, 4, 6, 7] => [11, 5, 8],
                [0, 1, 5, 6, 7] => [2, 6, 11],
                [0, 2, 3, 4, 5] => [2, 6, 8],
                [0, 2, 3, 4, 6] => [2, 6, 8],
                [0, 2, 3, 4, 7] => [2, 6, 8],
                [0, 2, 3, 5, 6] => [2, 6, 10],
                [0, 2, 3, 5, 7] => [2, 6, 9],
                [0, 2, 3, 6, 7] => [2, 6, 8],
                [0, 2, 4, 5, 6] => [2, 5, 10],
                [0, 2, 4, 5, 7] => [2, 5, 9],
                [0, 2, 4, 6, 7] => [2, 5, 8],
                [0, 2, 5, 6, 7] => [2, 6, 11],
                [0, 3, 4, 5, 6] => [2, 8, 10],
                [0, 3, 4, 5, 7] => [2, 8, 10],
                [0, 3, 4, 6, 7] => [2, 8, 11],
                [0, 3, 5, 6, 7] => [2, 6, 11],
                [0, 4, 5, 6, 7] => [3, 9, 11],
                [1, 2, 3, 4, 5] => [1, 6, 8],
                [1, 2, 3, 4, 6] => [1, 6, 8],
                [1, 2, 3, 4, 7] => [1, 6, 9],
                [1, 2, 3, 5, 6] => [4, 7, 10],
                [1, 2, 3, 5, 7] => [1, 6, 9],
                [1, 2, 3, 6, 7] => [4, 7, 11],
                [1, 2, 4, 5, 6] => [4, 8, 10],
                [1, 2, 4, 5, 7] => [1, 5, 9],
                [1, 2, 4, 6, 7] => [4, 8, 11],
                [1, 2, 5, 6, 7] => [11, 6, 1],
                [1, 3, 4, 5, 6] => [3, 8, 10],
                [1, 3, 4, 5, 7] => [3, 8, 10],
                [1, 3, 4, 6, 7] => [3, 8, 11],
                [1, 3, 5, 6, 7] => [3, 9, 11],
                [1, 4, 5, 6, 7] => [4, 9, 11],
                [2, 3, 4, 5, 6] => [2, 5, 10],
                [2, 3, 4, 5, 7] => [2, 7, 10],
                [2, 3, 4, 6, 7] => [2, 8, 11],
                [2, 3, 5, 6, 7] => [5, 9, 11],
                [2, 4, 5, 6, 7] => [5, 9, 11],
                [3, 4, 5, 6, 7] => [4, 9, 11],
                _ => []
            };
        }
    }

    #endregion P2C Params
}
