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
        public readonly P3EStateParams P3E = new();
    }

    #region P3E 连击的三重奏 3500-3550

    [ScriptMethod(name: "=============《P3E 连击的三重奏》=============",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P3E_连击的三重奏_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P3E_连击阶段转换",
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9958"],
        userControl: Debugging)]
    public void P3E_连击阶段转换(Event ev, ScriptAccessory sa)
    {
        _ucob.当前阶段 = 3500;
        _pd.Init("P3连击");
        _pd.AddPriorities([1, 2, 3, 4, 5, 6, 7, 8]);
        sa.DebugMsg($"{_ucob.当前阶段}");
    }
    
    [ScriptMethod(name: "P3E_连击指路准备",
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9958"],
        userControl: true)]
    public void P3E_连击指路准备(Event ev, ScriptAccessory sa)
    {
        var basePos = new Vector3(0, 0, 15);
        List<float> rotDeg = [-120, 120, -155, 155, -85, 85, -20, 20];
        for (int i = 0; i < sa.Data.PartyList.Count; i++)
        {
            var color = i switch
            {
                0 or 1 => new Vector4(0.1f, 0.1f, 1, 1),
                2 or 3 => new Vector4(0.1f, 1f, 0.1f, 1),
                _ => new Vector4(1, 0.1f, 0.1f, 1),
            };
            sa.DrawLine(Center, 0, 0, 6500, $"P3E_{_ucob.当前阶段}_连击指路准备_指引线{i}",
                rotDeg[i].DegToRad(), 20f, 25f, color);
            
            if (!Debugging && sa.GetMyIndex() != i) continue;
            var member = sa.Data.PartyList[i];
            sa.DrawGuidance(member, basePos.RotateAndExtend(Center, rotDeg[i].DegToRad()), 
                0, 6500, $"P3E_{_ucob.当前阶段}_连击指路准备{i}", sa.Data.DefaultSafeColor);
        }
    }
    
    [ScriptMethod(name: "P3E_连击阶段陨石流范围", 
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9958"],
        userControl: true)]
    public void P3E_连击阶段陨石流范围(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3500) return;
        var color = new Vector4(0.4f, 1, 1, 1.5f);
        执行台词连续技绘图(sa, NaelQuoteSkills.陨石流, 4000, 15000, color);
    }
    
    [ScriptMethod(name: "P3E_连击阶段三点一线", 
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9958"],
        userControl: true)]
    public void P3E_连击阶段三点一线(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3500) return;
        
        var color = new Vector4(1f, 1f, 0f, 1f);
        for (var i = 0; i < _ucob.拘束器坐标.Count; i++)
        {
            var rad = _ucob.拘束器坐标[i].GetRadian(Center);
            sa.DrawLine(Center, 0, 4000, 10000, $"P3E_{_ucob.当前阶段}_连击阶段三点一线", rad, 20f, 25f, color);
        }
    }

    [ScriptMethod(name: "P3E_黑球搭档连线",
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0076"],
        userControl: true, suppress: 500)]
    public async void P3E_黑球搭档连线(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3500) return;
        
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _pd.GetEntryAtRank(2, true).Value >= 100,
            ])) return;
        
        if (!Debugging && _pd[sa.GetMyIndex()] < 100) return;
        var color = new Vector4(1, 1, 0, 1);
        
        for (int i = 0; i < 3; i++)
        {
            var idx1 = _pd.GetEntryAtRank(i, true).Key;
            var idx2 = _pd.GetEntryAtRank((i + 1) % 3, true).Key;
            sa.DrawConnection(sa.Data.PartyList[idx1], sa.Data.PartyList[idx2], 
                0, 20000, $"P3E_{_ucob.当前阶段}_黑球搭档连线{i}", color);
        }
    }
    
    [ScriptMethod(name: "P3E_黑球队列计算",
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0076"],
        userControl: Debugging, suppress: 500)]
    public async void P3E_黑球队列计算(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3500) return;
        if (!_ucob.P3E.连击撞球截球玩家.Contains(-1)) return;
        
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _pd.GetEntryAtRank(2, true).Value >= 100,
            ])) return;

        _ucob.P3E.连击点名玩家 = _pd.SelectHighestEntries(3).Select(x => x.Key).ToList();
        _ucob.P3E.求解连击撞球截球玩家();
        sa.DebugMsg($"撞球截球玩家：{string.Join(", ", 
            _ucob.P3E.连击撞球截球玩家.Select(x => sa.GetPlayerJobByIndex(x)))}");
    }

    [ScriptMethod(name: "P3E_黑球指路",
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9902"],
        userControl: true)]
    public async void P3E_黑球指路(Event ev, ScriptAccessory sa)
    {
        const int 黑球组数 = 3;
        const int 小队人数 = 8;

        try
        {
            var runId = _runId;

            if (_ucob.当前阶段 != 3500) return;
            if (_ucob.P3E.连击黑球绘图完成) return;

            // 等待黑球分配完成、拘束器坐标完整、小队成员就绪
            if (!await WaitUntilConditions(
                conditions:
                [
                    () => !_ucob.P3E.连击撞球截球玩家.Contains(-1),
                    () => _ucob.拘束器坐标.Count == 黑球组数,
                    () => sa.Data.PartyList.Count == 小队人数,
                ])) return;

            // 异步等待结束后重新检查战斗状态
            if (_runId != runId) return;
            if (_ucob.当前阶段 != 3500) return;
            if (_ucob.P3E.连击黑球绘图完成) return;

            // 获取本次绘图使用的数据快照
            var 撞球截球玩家 = _ucob.P3E.连击撞球截球玩家.ToArray();
            var 拘束器坐标 = _ucob.拘束器坐标.ToArray();
            var 小队成员 = sa.Data.PartyList.ToArray();

            // 校验数据完整性
            if (撞球截球玩家.Length != 黑球组数 * 2) return;
            if (拘束器坐标.Length != 黑球组数) return;
            if (小队成员.Length != 小队人数) return;

            // 校验全部撞球、截球玩家的队伍索引
            if (撞球截球玩家.Any(idx => idx < 0 || idx >= 小队成员.Length))
                return;

            var myIndex = Array.IndexOf(小队成员, sa.Data.Me);
            if (myIndex < 0) return;

            // 避免多个相同技能事件重复绘图
            lock (_stateLock)
            {
                if (_runId != runId) return;
                if (_ucob.当前阶段 != 3500) return;
                if (_ucob.P3E.连击黑球绘图完成) return;

                _ucob.P3E.连击黑球绘图完成 = true;
            }

            for (int i = 0; i < 黑球组数; i++)
            {
                var 撞球索引 = 撞球截球玩家[i];
                var 截球索引 = 撞球截球玩家[i + 黑球组数];

                if (!Debugging && myIndex != 撞球索引 && myIndex != 截球索引)
                    continue;

                var 撞球玩家 = 小队成员[撞球索引];
                var 截球玩家 = 小队成员[截球索引];
                var 目标坐标 = 拘束器坐标[i];

                // 撞球玩家立即前往拘束器
                sa.DrawGuidance(撞球玩家, 目标坐标,
                    0, 5000, $"P3E_3500_黑球指路{撞球索引}",
                    sa.Data.DefaultSafeColor);

                // 截球玩家准备
                sa.DrawGuidance(截球玩家, 目标坐标,
                    0, 5000, $"P3E_3500_黑球指路{截球索引}准备",
                    sa.Data.DefaultDangerColor);

                // 五秒后截球玩家前往拘束器
                sa.DrawGuidance(截球玩家, 目标坐标,
                    5000, 10000, $"P3E_3500_黑球指路{截球索引}",
                    sa.Data.DefaultSafeColor);
            }
        }
        catch (Exception ex)
        {
            sa.DebugMsg($"黑球指路绘图异常：{ex}");
        }
    }

    [ScriptMethod(name: "P3E_大地摇动点名收集",
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0028"],
        userControl: Debugging)]
    public void P3E_大地摇动点名收集(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3500) return;
        lock (_stateLock)
        {
            if (_pd.ActionCount >= 4)
                return;
            var tidx = sa.GetPlayerIdIndex((uint)ev.TargetId);
            if (!sa.IsValidPartyIndex(tidx)) return;
            _pd.AddPriority(tidx, 1000);
            _pd.AddActionCount();
            sa.Method.RemoveDraw($"GEN_拘束器内黑球爆炸范围.*");
        }
    }

    [ScriptMethod(name: "P3E_大地摇动搭档连线",
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0028"],
        userControl: true, suppress: 500)]
    public async void P3E_大地摇动搭档连线(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3500) return;
        
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _pd.ActionCount == 4,
                () => _ucob.P3E.大地摇动搭档连线绘图版本 <= _ucob.P3E.大地摇动判定次数
            ])) return;
        
        _ucob.P3E.大地摇动搭档连线绘图版本++;
        var color = new Vector4(1, 1, 0, 1);

        List<int> pidx = _ucob.P3E.大地摇动搭档连线绘图版本 == 1
            ? _pd.SelectHighestEntries(4).Select(x => x.Key).ToList()
            : _pd.SelectLowestEntries(4).Select(x => x.Key).ToList();
        
        if (!Debugging && !pidx.Contains(sa.GetMyIndex())) return;
        for (int i = 0; i < 4; i++)
        {
            var draw = sa.DrawConnection(sa.Data.PartyList[pidx[i]], sa.Data.PartyList[pidx[(i + 1) % 4]], 0, 5000,
                $"P3E_{_ucob.当前阶段}_大地摇动搭档连线{i}", color, draw: false);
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

    [ScriptMethod(name: "P3E_大地摇动指引线",
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0028"],
        userControl: true, suppress: 500)]
    public async void P3E_大地摇动指引线(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3500) return;
        
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _pd.ActionCount == 4,
                () => _ucob.P3E.大地摇动指引线绘图版本 <= _ucob.P3E.大地摇动判定次数
            ])) return;
        
        _ucob.P3E.大地摇动指引线绘图版本++;
        float[] rotDegs = _ucob.P3E.大地摇动指引线绘图版本 == 1 ? [-40, 40, -100, 100]: [-80, 80, -140, 140];
        var isFirstRound = _pd.GetRankOfKey(sa.GetMyIndex(), true) <= 3;
        if (!Debugging && (isFirstRound ^ (_ucob.P3E.大地摇动指引线绘图版本 == 1))) return;

        var color = Vector4.One;
        foreach (var deg in rotDegs)
            sa.DrawLine(Center, 0, 0, 5000, $"P3E_{_ucob.当前阶段}_大地摇动指引线", deg.DegToRad(), 20f, 25, color);
    }
    
    [ScriptMethod(name: "P3E_大地摇动指路",
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0028"],
        userControl: true, suppress: 500)]
    public async void P3E_大地摇动指路(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3500) return;
        
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _pd.ActionCount == 4,
                () => _ucob.P3E.大地摇动指路绘图版本 <= _ucob.P3E.大地摇动判定次数
            ])) return;
        
        _ucob.P3E.大地摇动指路绘图版本++;
        var safePos = _ucob.P3E.大地摇动指路绘图版本 == 1 ? new Vector3(0, 0, -8.5f) : new Vector3(0, 0, 8.5f);

        List<int> pidx = _ucob.P3E.大地摇动指路绘图版本 == 1
            ? _pd.SelectHighestEntries(4).Select(x => x.Key).ToList()
            : _pd.SelectLowestEntries(4).Select(x => x.Key).ToList();
        var myIndex = sa.GetMyIndex();

        // float[] rotDegs = _ucob.P3E.大地摇动指路绘图版本 == 1
        //     ? [-100, -20, 20, 100]
        //     : [-140, -80, 80, 140];
        
        for (int i = 0; i < pidx.Count; i++)
        {
            var memberIndex = pidx[i];
            if (!Debugging && myIndex != memberIndex) continue;
            var member = sa.Data.PartyList[memberIndex];
            
            // 不太理想，思路保留，功能注释
            // var drawGuidance = sa.DrawGuidance(member, Center,
            //     0, 5000, $"P3E_{_ucob.当前阶段}_大地摇动指路{memberIndex}", sa.Data.DefaultSafeColor, draw: false);
            // sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Displacement, drawGuidance, dp =>
            // {
            //     List<int> tempPidx = pidx
            //         .Select(x => new { Index = x, Member = sa.GetById(sa.Data.PartyList[x]) })
            //         .Where(x => x.Member != null)
            //         .OrderBy(x => x.Member!.Position.GetRadian(Center))
            //         .Select(x => x.Index)
            //         .ToList();
            //     if (tempPidx.Count != rotDegs.Length) return;
            //     var targetIdx = tempPidx.IndexOf(memberIndex);
            //     if (targetIdx < 0) return;
            //     dp.TargetPosition = new Vector3(0, 0, 15).RotateAndExtend(Center, rotDegs[targetIdx].DegToRad());
            // });

            if (SpecialMode)
                sa.DrawCountDown(member, 50);
            if (myIndex != memberIndex) continue;
            sa.TextInfo("引导大地摇动");
            sa.TTS("引导大地摇动");
        }

        for (int i = 0; i < sa.Data.PartyList.Count; i++)
        {
            if (pidx.Contains(i)) continue;
            if (!Debugging && myIndex != i) continue;
            sa.DrawGuidance(sa.Data.PartyList[i], safePos,
                0, 5000, $"P3E_{_ucob.当前阶段}_大地摇动指路{i}", sa.Data.DefaultSafeColor);
            if (myIndex != i) continue;
            sa.TextInfo("前往安全区，四角预占位");
            sa.TTS("前往安全区，四角预占位");
        }
    }

    [ScriptMethod(name: "P3E_转阶段与刷新技能",
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9946"],
        userControl: Debugging, suppress: 500)]
    public void P3E_转阶段与刷新技能(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段 != 3500) return;
        _ucob.P3E.大地摇动判定次数++;
        if (_ucob.P3E.大地摇动判定次数 < 2) return;
        sa.Method.RemoveDraw(@".*_3500.*");
        _ucob.当前阶段 = 3550;
        _ucob.P3.获得阶段技能循环轴(_ucob.当前阶段);
        sa.DebugMsg($"{_ucob.当前阶段}");
    }

    #endregion P3E 连击的三重奏 3500-3550

    #region P3E Params

    private class P3EStateParams
    {
        public List<int> 连击点名玩家 = [];
        public int[] 连击撞球截球玩家 = [-1, -1, -1, -1, -1, -1];
        public bool 连击黑球绘图完成 = false;
        public int 大地摇动搭档连线绘图版本 = 0;
        public int 大地摇动指引线绘图版本 = 0;
        public int 大地摇动指路绘图版本 = 0;
        public int 大地摇动判定次数 = 0;

        public void 连击参数重置()
        {
            连击点名玩家 = [];
            连击撞球截球玩家 = [-1, -1, -1, -1, -1, -1];
            连击黑球绘图完成 = false;
            大地摇动搭档连线绘图版本 = 0;
            大地摇动指引线绘图版本 = 0;
            大地摇动指路绘图版本 = 0;
            大地摇动判定次数 = 0;
        }

        public void 求解连击撞球截球玩家()
        {
            // 三组撞球与截球的优先级
            // H2 ST D2 D4 D3 D1 MT H1
            int[] pdGroup1 = [3, 1, 5, 7, 6, 4, 0, 2];
            // D3 D4 D1 D2 MT ST H1 H2
            int[] pdGroup2 = [6, 7, 4, 5, 0, 1, 2, 3];
            // H1 MT D1 D4 D3 D2 ST H2
            int[] pdGroup3 = [2, 0, 4, 7, 6, 5, 1, 3];

            连击撞球截球玩家 = [-1, -1, -1, -1, -1, -1];
            int[][] pdGroups = [pdGroup1, pdGroup2, pdGroup3];
            var 未分配撞球玩家 = new HashSet<int>(连击点名玩家);
            var 撞球玩家 = new HashSet<int>();
            var 截球玩家 = new HashSet<int>();

            for (var pIdx = 0;
                pIdx < pdGroups.Min(group => group.Length) && 撞球玩家.Count < 3;
                pIdx++)
            {
                for (var gIdx = 0; gIdx < pdGroups.Length; gIdx++)
                {
                    if (连击撞球截球玩家[gIdx] != -1) continue;

                    var player = pdGroups[gIdx][pIdx];
                    if (!未分配撞球玩家.Remove(player)) continue;

                    连击撞球截球玩家[gIdx] = player;
                    撞球玩家.Add(player);
                }
            }

            for (var gIdx = 0; gIdx < pdGroups.Length; gIdx++)
            {
                for (var pIdx = 0; pIdx < pdGroups[gIdx].Length; pIdx++)
                {
                    var player = pdGroups[gIdx][pIdx];
                    if (撞球玩家.Contains(player) || !截球玩家.Add(player)) continue;

                    连击撞球截球玩家[gIdx + 3] = player;
                    break;
                }
            }
        }
    }

    #endregion P3E Params
}
