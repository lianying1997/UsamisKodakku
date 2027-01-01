using System;
using KodakkuAssist.Module.GameEvent;
using KodakkuAssist.Script;
using KodakkuAssist.Module.GameEvent.Struct;
using KodakkuAssist.Module.Draw;
using KodakkuAssist.Data;
using KodakkuAssist.Module.Draw.Manager;
using KodakkuAssist.Module.GameOperate;
using KodakkuAssist.Module.GameEvent.Types;
using KodakkuAssist.Extensions;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Numerics;
using Newtonsoft.Json;
using System.Linq;
using System.ComponentModel;
using Dalamud.Utility.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using Lumina.Excel.Sheets;

namespace UsamisKodakku.Scripts._06_EndWalker.TopReborn;

public partial class TopReborn
{
    private partial class RuntimeParams
    {
        public readonly P1StateParams P1 = new();
    }

    // 十位为麻将，个位为职能优先值。两阶段都只在每组恰好两人时发布结果。
    private sealed record P1MahjongGroup(int Number, int HighPriorityPlayer, int LowPriorityPlayer)
    {
        public bool Contains(int playerIndex)
            => playerIndex == HighPriorityPlayer || playerIndex == LowPriorityPlayer;

        public int TowerRound => Number;
        public int TetherRound => (Number + 1) % 4 + 1;
    }

    private static readonly uint[] P1MahjongStatusIds = [3004, 3005, 3006, 3451];

    private static P1MahjongGroup? FindP1MahjongGroup(P1MahjongGroup[] groups, int playerIndex)
    {
        foreach (var group in groups)
        {
            if (group.Contains(playerIndex))
            {
                return group;
            }
        }
        return null;
    }

    private void InitP1Mahjong(double phase, string title)
    {
        lock (_stateLock)
        {
            _top.当前阶段 = phase;
            _top.P1.麻将分组 = [];
            _pd.Init(title);
            _pd.AddPriorities(HtdhBasePriorities);
            _p1ATowerMarkRound = 0;
        }
    }

    private static void RecordP1Mahjong(PriorityDict pd, int playerIndex, uint statusId)
    {
        if (playerIndex < 0 || playerIndex >= 8 || pd[playerIndex] >= 10)
        {
            return;
        }

        int priority;
        switch (statusId)
        {
            case 3004:
                priority = 10;
                break;
            case 3005:
                priority = 20;
                break;
            case 3006:
                priority = 30;
                break;
            case 3451:
                priority = 40;
                break;
            default:
                return;
        }

        pd.AddPriority(playerIndex, priority);
        pd.AddActionCount();
    }

    private static P1MahjongGroup[] SolveP1MahjongGroups(PriorityDict pd)
    {
        if (pd.Entries.Count != 8 || pd.ActionCount != 8)
        {
            return [];
        }

        var sorted = pd.SelectLowestEntries(8);
        var groups = new P1MahjongGroup[4];
        for (int i = 0; i < 4; i++)
        {
            var first = sorted[i * 2];
            var second = sorted[i * 2 + 1];
            int number = first.Value / 10;
            if (number < 1 || number > 4 || second.Value / 10 != number)
            {
                return [];
            }
            if (i > 0 && groups[i - 1].Number == number)
            {
                return [];
            }
            groups[i] = new P1MahjongGroup(number, first.Key, second.Key);
        }
        return groups;
    }

    private async void CollectP1Mahjong(Event ev, ScriptAccessory sa, double phase)
    {
        if (ev.SourceId == 0)
        {
            return;
        }

        int runId = _runId;
        lock (_stateLock)
        {
            if (_top.当前阶段 != phase || _top.P1.麻将分组.Length != 0)
            {
                return;
            }
            int playerIndex = sa.GetPlayerIdIndex((uint)ev.TargetId);
            if (playerIndex < 0 || playerIndex >= 8 || _pd[playerIndex] >= 10)
            {
                return;
            }

            RecordP1Mahjong(_pd, playerIndex, ev.StatusId);
            if (_pd.ActionCount == 8)
            {
                _top.P1.麻将分组 = SolveP1MahjongGroups(_pd);
                PublishP1CommanderPlan(sa);
            }
            if (_pd.ActionCount != 1)
            {
                return;
            }
        }

        // 第一个有效事件安排一次补查，个人指路不依赖 Commander 是否开启。
        await Task.Delay(150);
        lock (_stateLock)
        {
            if (runId != _runId || _top.当前阶段 != phase || _top.P1.麻将分组.Length != 0)
            {
                return;
            }
            FillMissingP1Mahjong(sa);
            PublishP1CommanderPlan(sa);
            if (_top.P1.麻将分组.Length == 0)
            {
                sa.DebugMsg($"P1 麻将分组尚未齐全，已记录 {_pd.ActionCount} 人，继续等待事件");
            }
        }
    }

    // 仅当 StatusAdd 没有收齐时，用队员身上的状态补齐缺项。
    private void FillMissingP1Mahjong(ScriptAccessory sa)
    {
        for (int i = 0; i < 8; i++)
        {
            if (_pd[i] >= 10)
            {
                continue;
            }
            var player = GetPartyBattleChara(sa, i);
            if (player == null)
            {
                continue;
            }
            foreach (uint statusId in P1MahjongStatusIds)
            {
                if (!player.HasStatus(statusId))
                {
                    continue;
                }
                RecordP1Mahjong(_pd, i, statusId);
                break;
            }
        }
        _top.P1.麻将分组 = SolveP1MahjongGroups(_pd);
    }

    #region P1A 循环程序

    [ScriptMethod(name: "———————— 《P1A 循环程序》 ————————", eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P1A_循环程序_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "*P1_欧米茄_透明化", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31491"], userControl: Debugging)]
    public void P1_欧米茄_透明化(Event ev, ScriptAccessory sa)
    {
        if (!SpecialMode) return;
        if (sa.GetById(ev.SourceId) is not { } obj) return;
        if (obj.DataId != 15708) return;
        sa.AlphaModify(obj, 0.3f);
    }
    
    [ScriptMethod(name: "P1A_循环程序_分P", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31491"], userControl: Debugging)]
    public void P1A_循环程序_分P(Event ev, ScriptAccessory sa)
    {
        InitP1Mahjong(1.1, "P1线塔");
        sa.DebugMsg($"当前阶段为：{_top.当前阶段}");
        _top.P1.BossId = ev.TargetId;
    }

    [ScriptMethod(name: "P1A_循环程序_Buff记录", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(3004|3005|3006|3451)$"], userControl: Debugging)]
    public void P1A_循环程序_Buff记录(Event ev, ScriptAccessory sa)
        => CollectP1Mahjong(ev, sa, 1.1);

    [ScriptMethod(name: "P1A_循环程序_塔收集", eventType: EventTypeEnum.ObjectChanged, eventCondition: ["Operate:Add", "DataId:2013245"], userControl: Debugging)]
    public async void P1A_循环程序_塔收集(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 1.1) return;
        if (_top.P1.线塔轮次 != 0)
        {
            if (!await WaitUntilConditions([() => _top.P1.前一轮绘图清除完毕])) return;
        }

        lock (_stateLock)
        {
            var towerPos = ev.SourcePosition;
            var towerPriority = towerPos.GetRadian(Center).RadianToRegion(4, baseRegionIdx: 2, isDiagDiv: true, isCw: true);   // 以北为0，顺时针增加
            _top.P1.塔字典[towerPriority] = towerPos;
            // sa.DebugMsg($"在第 {_top.P1.线塔轮次} 轮收集到方位 {towerPriority} 的塔");
            if (_top.P1.塔字典.Count != 2) return;
            _top.P1.线塔轮次++;
            sa.DebugMsg($"线塔轮次增加 {_top.P1.线塔轮次} ");
            _top.P1.每轮塔收集完毕 = true;
            _top.P1.前一轮绘图清除完毕 = false;
        }
    }

    [ScriptMethod(name: "P1A_循环程序_集合提醒", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31491"], userControl: true)]
    public void P1A_循环程序_集合提醒(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 1.1) return;
        sa.Method.TextInfo("Boss背后集合", 2000);
        sa.Method.TTS("Boss背后集合");
    }

    [ScriptMethod(name: "P1A_循环程序_开始站位提醒", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(3004|3005|3006|3451)$"])]
    public void P1A_循环程序_开始站位提醒(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 1.1) return;
        if (ev.TargetId != sa.Data.Me) return;

        var isFirstTether = ev.StatusId == 3006;
        sa.Method.TextInfo(isFirstTether ? "靠前接线" : "靠后", 3000);
        sa.Method.TTS(isFirstTether ? "靠前接线" : "靠后");
    }

    [ScriptMethod(name: "P1A_循环程序_清理绘图", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3149[67])$"], suppress: 100, userControl: Debugging)]
    public void P1A_循环程序_清理绘图(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 1.1) return;

        sa.DebugMsg($"清除循环程序绘图 Round {_top.P1.线塔轮次}");

        sa.Method.RemoveDraw($"P1_循环程序_R{_top.P1.线塔轮次}.*");
        _top.P1.塔字典 = new Dictionary<int, Vector3>();
        _top.P1.前一轮绘图清除完毕 = true;

        if (_top.P1.线塔轮次 < 4) return;
        sa.Method.RemoveDraw("P1_循环程序_接线范围_.*");
    }

    [ScriptMethod(name: "P1A_循环程序_线塔处理位置", eventType: EventTypeEnum.ObjectChanged, eventCondition: ["Operate:Add", "DataId:2013245"], suppress: 500)]
    public async void P1A_循环程序_线塔处理位置(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 1.1) return;
        var runId = _runId;
        if (!await WaitUntilConditions([() => _top.P1.每轮塔收集完毕])) return;
        try
        {
            if (!await WaitUntilConditions([() => _top.P1.麻将分组.Length == 4]) ||
                runId != _runId || _top.当前阶段 != 1.1) return;
            int myIndex = sa.GetMyIndex();
            var myGroup = FindP1MahjongGroup(_top.P1.麻将分组, myIndex);
            if (myGroup == null) return;
            int myTowerRound = myGroup.TowerRound;
            int myLineRound = myGroup.TetherRound;
            bool isHighPrior = myGroup.HighPriorityPlayer == myIndex;
            if (_top.P1.线塔轮次 == myTowerRound)
            {
                var myTower = isHighPrior ? _top.P1.塔字典.MinBy(kvp => kvp.Key) : _top.P1.塔字典.MaxBy(kvp => kvp.Key);
                // sa.DebugMsg($"现在是第 {_top.P1.线塔轮次} 轮线塔，是玩家的塔轮次，玩家需踩方位为 {myTower.Key} 的塔（以北为0，顺时针增加）");
                sa.DrawGuidance(myTower.Value, 0, 9000, $"P1_循环程序_R{_top.P1.线塔轮次}_塔站位", sa.Data.DefaultSafeColor);
                sa.DrawCircle(myTower.Value, 0, 9000, $"P1_循环程序_R{_top.P1.线塔轮次}_塔范围", 3f, sa.Data.DefaultSafeColor);
            }
            else if (_top.P1.线塔轮次 == myLineRound)
            {
                var myLineRegion = isHighPrior ? 0 : 3;
                while (_top.P1.塔字典.ContainsKey(myLineRegion))
                {
                    myLineRegion += isHighPrior ? 1 : -1;
                    if (myLineRegion is < 4 and > -1) continue;
                    sa.Log.Error($"没有找到玩家接线安全区");
                    return;
                }
                var myLinePos = new Vector3(100, 0, 85).RotateAndExtend(Center, myLineRegion * -90f.DegToRad());
                // sa.DebugMsg($"现在是第 {_top.P1.线塔轮次} 轮线塔，是玩家的线轮次，玩家需将线接到方位 {myLineRegion} （以北为0，顺时针增加）");
                sa.DrawGuidance(myLinePos, 0, 9000, $"P1_循环程序_R{_top.P1.线塔轮次}_线站位", sa.Data.DefaultSafeColor);
            }
            else
            {
                var tower1Safe = new Vector3(100, 0, 86).RotateAndExtend(Center, _top.P1.塔字典.First().Key * -90f.DegToRad());
                var tower2Safe = new Vector3(100, 0, 86).RotateAndExtend(Center, _top.P1.塔字典.Last().Key * -90f.DegToRad());
                sa.DrawGuidance(tower1Safe, 0, int.MaxValue, $"P1_循环程序_R{_top.P1.线塔轮次}_闲站位",
                    sa.Data.DefaultSafeColor, update: dp =>
                    {
                        if (runId != _runId || _top.当前阶段 != 1.1) return;
                        var pos = sa.Data.MyObject.Position;
                        dp.TargetPosition = Vector3.DistanceSquared(pos, tower1Safe) < Vector3.DistanceSquared(pos, tower2Safe)
                            ? tower1Safe : tower2Safe;
                    });

                if (_top.P1.线塔轮次 < myTowerRound)
                {
                    sa.DrawCircle(_top.P1.塔字典.First().Value, 0, 9000, $"P1_循环程序_R{_top.P1.线塔轮次}_塔1范围危险", 3f, sa.Data.DefaultDangerColor);
                    sa.DrawCircle(_top.P1.塔字典.Last().Value, 0, 9000, $"P1_循环程序_R{_top.P1.线塔轮次}_塔2范围危险", 3f, sa.Data.DefaultDangerColor);
                }

            }
        }
        finally
        {
            if (runId == _runId) _top.P1.每轮塔收集完毕 = false;
        }
    }

    [ScriptMethod(name: "P1A_循环程序_接线标记", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(31496)$", "TargetIndex:1"], suppress: 500)]
    public async void P1A_循环程序_接线标记(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 1.1) return;
        var runId = _runId;
        await WaitUntilConditions([() => _top.P1.每轮塔收集完毕], timeoutMs: 1000);
        if (runId != _runId || _top.当前阶段 != 1.1) return;

        var groups = _top.P1.麻将分组;
        int myIndex = sa.GetMyIndex();
        var myGroup = FindP1MahjongGroup(groups, myIndex);
        if (myGroup == null || myGroup.TetherRound != _top.P1.线塔轮次) return;

        // 接前一组同优先级玩家的线，一麻接四麻。
        int prevNumber = myGroup.Number == 1 ? 4 : myGroup.Number - 1;
        P1MahjongGroup? prevGroup = null;
        foreach (var group in groups)
        {
            if (group.Number == prevNumber)
            {
                prevGroup = group;
                break;
            }
        }
        if (prevGroup == null) return;
        int targetPartyIndex = myGroup.HighPriorityPlayer == myIndex
            ? prevGroup.HighPriorityPlayer
            : prevGroup.LowPriorityPlayer;

        var dp = sa.DrawLine(ev.TargetId, sa.Data.PartyList[targetPartyIndex], 0, 9000,
            $"P1_循环程序_R{_top.P1.线塔轮次}_接线标记", 0, 5, 10, sa.Data.DefaultSafeColor, byY: true, draw: false);
        sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Line, dp);
    }

    [ScriptMethod(name: "P1A_循环程序_接线标记移除", eventType: EventTypeEnum.Tether, eventCondition: ["Id:0059"], userControl: Debugging)]
    public void P1A_循环程序_接线标记移除(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 1.1) return;
        if (ev.SourceId != sa.Data.Me) return;
        sa.Method.RemoveDraw($"P1_循环程序_R{_top.P1.线塔轮次}_接线标记");
    }

    [ScriptMethod(name: "P1A_循环程序_接线玩家大圈绘图", eventType: EventTypeEnum.Tether, eventCondition: ["Id:0059"], userControl: true)]
    public void P1A_循环程序_接线玩家大圈绘图(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 1.1) return;

        if (Interlocked.Exchange(ref _top.P1.接线圈已创建, 1) != 0) return;
        var runId = _runId;
        var bossId = _top.P1.BossId;
        foreach (var member in sa.Data.PartyList)
        {
            var index = sa.GetPlayerIdIndex(member);
            sa.DrawCircle(member, 0, int.MaxValue, $"P1_循环程序_接线范围_{index}", 0, sa.Data.DefaultDangerColor, update: dp =>
            {
                dp.Scale = Vector2.Zero;
                if (runId != _runId || _top.当前阶段 != 1.1) return;
                if (_top.P1.前一轮绘图清除完毕) return;

                var groups = _top.P1.麻将分组;
                if (groups.Length != 4) return;
                bool isCurrentTetherPlayer = false;
                foreach (var group in groups)
                {
                    if (group.TetherRound == _top.P1.线塔轮次 && group.Contains(index))
                    {
                        isCurrentTetherPlayer = true;
                        break;
                    }
                }
                if (!isCurrentTetherPlayer) return;

                if (sa.GetById(member) is not IBattleChara player) return;
                if (Vector3.DistanceSquared(player.Position, Center) < 5f * 5f) return;

                var sources = sa.GetTetherSource(player, 0x59);
                if (sources.Count != 1 || sources[0] != bossId) return;

                dp.Scale = new Vector2(15);
            });
        }
    }

    #endregion P1A 循环程序

    #region P1B 全能之主

    [ScriptMethod(name: "———————— 《P1B 全能之主》 ————————", eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P1B_全能之主_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P1B_全能之主_分P", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31499"], userControl: Debugging)]
    public void P1B_全能之主_分P(Event ev, ScriptAccessory sa)
    {
        InitP1Mahjong(1.2, "P1全能之主");
        _top.P1.全能之主轮次 = 1;
    }

    [ScriptMethod(name: "P1B_全能之主_Buff记录", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(3004|3005|3006|3451)$"], userControl: Debugging)]
    public void P1B_全能之主_Buff记录(Event ev, ScriptAccessory sa)
        => CollectP1Mahjong(ev, sa, 1.2);

    [ScriptMethod(name: "P1B_全能之主_顺逆时针记录", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(31501|32368)$"], userControl: Debugging)]
    public void P1B_全能之主_顺逆时针记录(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 1.2) return;
        if (_top.P1.全能之主顺逆时针判断完毕) return;

        const uint FIRST_FLAME = 31501;
        const uint REST_FLAME = 32368;

        lock (_top.P1)
        {
            if (ev.ActionId == FIRST_FLAME && _top.P1.全能之主第一次角度寄存 < -8)
            {
                _top.P1.全能之主第一次角度寄存 = ev.SourceRotation;
                sa.DebugMsg($"得到全能之主第一次角度寄存 {_top.P1.全能之主第一次角度寄存.RadToDeg()}");
                _top.P1.全能之主第一次角度寄存完毕事件 = true;
            }

            if (ev.ActionId == REST_FLAME)
            {
                float diff = ev.SourceRotation.GetDiffRad(_top.P1.全能之主第一次角度寄存);
                sa.DebugMsg($"计算当前角度{ev.SourceRotation.RadToDeg()} 与 前一次的差为 {diff.RadToDeg()}");
                if (MathF.Abs(diff) > float.Pi / 2) return;
                _top.P1.全能之主为顺时针 = diff < 0;
                _top.P1.全能之主顺逆时针判断完毕 = true;
                sa.DebugMsg($"全能之主方向判断完毕，{(diff < 0 ? "顺" : "逆")}时针");
                _top.P1.全能之主顺逆时针判断完毕事件 = true;
            }
        }
    }

    [ScriptMethod(name: "P1B_全能之主_起跑线", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(31501)$"], userControl: true)]
    public async void P1B_全能之主_起跑线(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 1.2) return;
        if (_top.P1.全能之主起跑线绘制完毕) return;
        _top.P1.全能之主起跑线绘制完毕 = true;

        if (!await WaitUntilConditions([() => _top.P1.全能之主第一次角度寄存完毕事件,
            () => _top.P1.麻将分组.Length == 4], timeoutMs: 6000)) return;
        if (_top.当前阶段 != 1.2) return;
        int myIndex = sa.GetMyIndex();
        var myGroup = FindP1MahjongGroup(_top.P1.麻将分组, myIndex);
        if (myGroup == null) return;
        bool isHighPrior = myGroup.HighPriorityPlayer == myIndex;
        var startRegion = _top.P1.全能之主第一次角度寄存.RadianToRegion(12, 8, isDiagDiv: true);
        startRegion = (startRegion + 3) % 12;     // 某个安全区角度
        sa.DebugMsg($"某个安全区角度是：{startRegion}，我是高优先级：{isHighPrior}，麻将为 {myGroup.Number}");
        var isNotMyRegion = startRegion < 6 ^ isHighPrior;
        if (isNotMyRegion)
            startRegion = (startRegion + 6) % 12;
        sa.DebugMsg($"最终决定的安全区角度：{startRegion}");
        var bossObj = sa.GetById(_top.P1.BossId);
        if (bossObj is null) return;
        var bossPos = bossObj.Position;

        var startRad = ((startRegion + 12 - 8) % 12 * 30f).DegToRad();
        // 绘制一条从boss本体出发到tempRad的线
        var dp = sa.DrawLine(bossPos, 0, 0, 6000, $"P1_全能之主_起跑线", startRad, 1f, 20f, sa.Data.DefaultSafeColor, draw: false);
        sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Arrow, dp);

        if (!await WaitUntilConditions([() => _top.P1.全能之主顺逆时针判断完毕事件], timeoutMs: 6000)) return;
        if (_top.当前阶段 != 1.2) return;
        var routeRad = startRad + (_top.P1.全能之主为顺时针 ? -float.Pi / 2 : float.Pi / 2);
        // 绘制顺逆时针表示
        for (int i = 0; i < 4; i++)
        {
            var basePoint = bossPos + new Vector3(0, 0, 1);
            var startPoint = basePoint.RotateAndExtend(bossPos, startRad, (i + 1) * 4.5f);
            var dp0 = sa.DrawLine(startPoint, 0, 0, 6000, $"P1_全能之主_起跑指针", routeRad, 1f, 2f, sa.Data.DefaultSafeColor, draw: false);
            sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Arrow, dp0);
        }

        _top.P1.全能之主第一次角度寄存完毕事件 = false;
        _top.P1.全能之主顺逆时针判断完毕事件 = false;
    }

    [ScriptMethod(name: "P1B_全能之主_轮次增加", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31502"], userControl: Debugging, suppress: 500)]
    public void P1B_全能之主_轮次增加(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 1.2) return;
        sa.Method.RemoveDraw($"P1_全能之主_R{_top.P1.全能之主轮次}.*");
        _top.P1.全能之主轮次++;
        if (_top.P1.全能之主轮次 > 4) return;
        sa.DebugMsg($"现在是 全能之主 第{_top.P1.全能之主轮次}轮");
    }

    [ScriptMethod(name: "P1B_全能之主_出去提示", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(349[567]|3424)$"])]
    public void P1B_全能之主_出去提示(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 1.2) return;

        if (ev.TargetId != sa.Data.Me) return;
        _top.P1.全能之主出去时间Framework = sa.Method.RegistFrameworkUpdateAction(Action);
        return;

        void Action()
        {
            var statusId = ev.StatusId;
            var dur = sa.GetStatusRemainingTime(sa.Data.MyObject, statusId);
            if (dur > 5f) return;
            sa.Method.TextInfo("出去出去", 2000);
            sa.Method.TTS("出去出去");
            sa.Method.UnregistFrameworkUpdateAction(_top.P1.全能之主出去时间Framework);
        }
    }

    [ScriptMethod(name: "P1B_全能之主_回头提示", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31502", "TargetIndex:1"])]
    public void P1B_全能之主_回头提示(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 1.2) return;
        if (ev.TargetId != sa.Data.Me) return;
        sa.Method.TextInfo("回头", 2000);
        sa.Method.TTS("回头");
    }

    [ScriptMethod(name: "P1B_全能之主_点名直线", eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0017"])]
    public void P1B_全能之主_点名直线(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 1.2) return;
        if (sa.Data.MyObject.IsTank()) return;  // 坦克无需关注
        bool isMe = ev.TargetId == sa.Data.Me;
        sa.DrawRect(_top.P1.BossId, ev.TargetId, 0, 5000, $"P1_全能之主_点名直线", 0, 6, 50, (isMe) ? sa.Data.DefaultSafeColor : sa.Data.DefaultDangerColor);
    }

    [ScriptMethod(name: "P1B_全能之主_后半指路", eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0017"], suppress: 15000)]
    public void P1B_全能之主_后半指路(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 1.2) return;
        var bossObj = sa.GetById(_top.P1.BossId);
        if (bossObj is null) return;
        var bossPos = bossObj.Position;

        List<float> rotDeg = [180, 180, -54, 54, -18, 18, -90, 90];
        int myIndex = sa.GetMyIndex();
        var pos = (bossPos + new Vector3(0, 0, 10)).RotateAndExtend(bossPos, rotDeg[myIndex].DegToRad(),
            sa.Data.MyObject.IsTank() ? 2.5f : 0);
        sa.DrawGuidance(pos, 0, 6000, $"P1_全能之主_后半指路", sa.Data.DefaultSafeColor);

        for (int i = 0; i < 8; i++)
        {
            var dp = sa.DrawLine(bossPos, 0, 0, 6000, $"P1_全能之主_指引线", rotDeg[i].DegToRad(), 20f, 20f, sa.Data.DefaultDangerColor, draw: false);
            dp.Color = i switch
            {
                0 or 1 => new Vector4(0.1f, 0.1f, 1, 1),
                2 or 3 => new Vector4(0.1f, 1f, 0.1f, 1),
                _ => new Vector4(1, 0.1f, 0.1f, 1),
            };
            sa.Method.SendDraw(DrawModeEnum.Vfx, DrawTypeEnum.Line, dp);
        }
    }

    [ScriptMethod(name: "P1B_全能之主_最远顺劈范围", eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0017"], suppress: 15000)]
    public void P1B_全能之主_最远顺劈范围(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 1.2) return;

        var runId = _runId;
        var bossId = _top.P1.BossId;
        var myIndex = sa.GetMyIndex();
        var isTank = sa.Data.MyObject.IsTank();
        for (var i = 0; i < 2; i++)
        {
            var slot = i;
            sa.DrawFan(bossId, sa.Data.Me, 0, int.MaxValue, $"P1_全能之主后半_顺劈状态{slot}",
                30f.DegToRad(), 0, 20, 0, Vector4.Zero, update: dp =>
                {
                    dp.Color = Vector4.Zero;
                    if (runId != _runId || _top.当前阶段 != 1.2 || sa.GetById(bossId) is not { } boss) return;
                    var party = sa.Data.PartyList;
                    int first = -1, second = -1;
                    float far = -1, next = -1;
                    for (var j = 0; j < party.Count; j++)
                    {
                        if (sa.GetById(party[j]) is not { } member || !member.IsValid()) continue;
                        var distance = Vector3.DistanceSquared(member.Position, boss.Position);
                        if (distance > far)
                        {
                            (second, next) = (first, far);
                            (first, far) = (j, distance);
                        }
                        else if (distance > next) (second, next) = (j, distance);
                    }
                    if (second < 0) return;
                    var inTopTwo = myIndex == first || myIndex == second;
                    var target = slot == 0 ? first : second;
                    if (isTank && (inTopTwo || target < 2)) return;
                    if (!isTank && inTopTwo && target != myIndex) return;
                    var safe = !isTank && !inTopTwo;
                    dp.TargetObject = party[safe ? slot : target];
                    dp.Radian = (safe ? 120f : 30f).DegToRad();
                    dp.Color = safe ? sa.Data.DefaultSafeColor : new Vector4(1f, 0.1f, 0.1f, 2f);
                });
        }
    }

    [ScriptMethod(name: "P1B_全能之主_扩散波动炮计数", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31504"], suppress: 200, userControl: Debugging)]
    public void P1B_全能之主_扩散波动炮计数(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 1.2) return;
        _top.P1.扩散波动炮次数++;

        if (_top.P1.扩散波动炮次数 == 5)
        {
            sa.Method.RemoveDraw($"P1.*");
        }
    }

    #endregion P1B 全能之主

    private class P1StateParams
    {
        public volatile P1MahjongGroup[] 麻将分组 = [];
        public ulong BossId = 0;

        public Dictionary<int, Vector3> 塔字典 = new();
        public int 线塔轮次 = 0;
        public DateTime 塔触发时间 = DateTime.MinValue;
        public volatile bool 每轮塔收集完毕;
        public volatile bool 前一轮绘图清除完毕;
        public int 接线圈已创建;

        public int 全能之主轮次 = 0;
        public bool 全能之主为顺时针 = false;
        public bool 全能之主起跑线绘制完毕 = false;
        public bool 全能之主顺逆时针判断完毕 = false;
        public float 全能之主第一次角度寄存 = -10;
        public volatile bool 全能之主顺逆时针判断完毕事件;
        public volatile bool 全能之主第一次角度寄存完毕事件;
        public string 全能之主出去时间Framework = "";
        public int 扩散波动炮次数 = 0;

        public void Reset(ScriptAccessory sa)
        {
            麻将分组 = [];
            BossId = 0;
            塔字典 = new Dictionary<int, Vector3>();
            线塔轮次 = 0;
            塔触发时间 = DateTime.MinValue;

            全能之主轮次 = 0;
            全能之主为顺时针 = false;
            全能之主起跑线绘制完毕 = false;
            全能之主顺逆时针判断完毕 = false;
            全能之主第一次角度寄存 = -10;

            sa.Method.UnregistFrameworkUpdateAction(全能之主出去时间Framework);

            全能之主出去时间Framework = "";

            sa.DebugMsg($"P1参数被reset");
        }

    }
}
