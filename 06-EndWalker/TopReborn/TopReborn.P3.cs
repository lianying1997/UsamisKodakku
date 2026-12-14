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
        public readonly P3StateParams P3 = new();
    }

    #region P3A 你好世界

    [ScriptMethod(name: "———————— 《P3A 你好世界》 ————————", eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P3A_你好世界_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "*P3_欧米茄_透明化", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31573"], userControl: true)]
    public void P3_欧米茄_透明化(Event ev, ScriptAccessory sa)
    {
        if (!SpecialMode) return;
        if (sa.GetById(ev.SourceId) is not { } obj) return;
        if (obj.DataId != 15717) return;
        sa.AlphaModify(obj, 0.5f);
    }
    
    [ScriptMethod(name: "P3A_你好世界_初始八方", eventType: EventTypeEnum.Targetable, eventCondition: ["DataId:15717"], userControl: true)]
    public void P3A_你好世界_初始八方(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 2.5) return;
        List<int> region = [4, 2, 6, 0, 7, 1, 5, 3];
        sa.DrawGuidance(new Vector3(100, 0, 105f).RotateAndExtend(Center, region[sa.GetMyIndex()] * 45f.DegToRad()), 0,
            5000, $"P3A_你好世界_初始八方", sa.Data.DefaultSafeColor);
    }

    [ScriptMethod(name: "P3A_你好世界_分P", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31573"], userControl: Debugging)]
    public void P3A_你好世界_分P(Event ev, ScriptAccessory sa)
    {
        _top.当前阶段 = 3;
        _top.P2.Reset(sa);
        _pd.Init("P3HW");
        _top.P3.BossId = ev.SourceId;

        ResetSupportUnitVisibility(sa);
    }

    [ScriptMethod(name: "P3A_你好世界_初始八方删除", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31573"], userControl: Debugging)]
    public void P3A_你好世界_初始八方删除(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 3) return;
        sa.Method.RemoveDraw($"P3A_你好世界_初始八方");
    }

    [ScriptMethod(name: "P3A_你好世界_Buff记录", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(343[6789]|3527)$"],
        userControl: Debugging)]
    public void P3A_你好世界_Buff记录(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 3) return;
        if (ev.SourceId == 0x00000000) return;
        const uint STACK_PREP = 3436;
        const uint DEFAMATION_PREP = 3437;
        const uint RED_ROT_PREP = 3438;
        const uint BLUE_ROT_PREP = 3439;
        const uint NEED_DEFAMATION = 3527;

        lock (_pd)
        {
            if (_pd.ActionCount >= 10) return;
            var score = ev.StatusId switch
            {
                BLUE_ROT_PREP   => 2,
                RED_ROT_PREP    => 4,
                STACK_PREP      => 1,
                DEFAMATION_PREP => 16,
                NEED_DEFAMATION => 8,
                _ => 0
            };
            _pd.AddPriority(sa.GetPlayerIdIndex((uint)ev.TargetId), score);
            _pd.AddActionCount();
            if (_pd.GetEntryAtRank(0, true).Value != 20) return;
            _top.P3.大圈是红塔 = true;

        }
    }

    [ScriptMethod(name: "P3A_你好世界_轮数增加", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(31599)$"],
        userControl: Debugging)]
    public void P3A_你好世界_轮数增加(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 3) return;
        _top.P3.你好世界轮数++;
        _top.P3.红塔位置 = 0;
        _top.P3.蓝塔位置 = 0;
        sa.DebugMsg($"现在是 你好世界 第{_top.P3.你好世界轮数}轮");
        sa.DebugMsg(_pd.ShowPriorities());
        _top.P3.你好世界轮数记录 = true;
    }

    [ScriptMethod(name: "P3A_你好世界_红蓝塔方位记录", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(3158[34])$"],
        userControl: Debugging)]
    public async void P3A_你好世界_红蓝塔方位记录(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 3) return;

        if (!await WaitUntilConditions([() => _top.P3.你好世界轮数记录], timeoutMs: 10000)) return;
        if (_top.当前阶段 != 3) return;

        const uint RED_TOWER = 31583;
        const uint BLUE_TOWER = 31584;

        lock (_pd)
        {
            var region = ev.SourcePosition.GetRadian(Center).RadianToRegion(8, isDiagDiv: true);
            if (ev.ActionId == RED_TOWER)
                AddTowerParam(ref _top.P3.红塔位置, region);
            else
                AddTowerParam(ref _top.P3.蓝塔位置, region);
            if (_top.P3.红塔位置 / 100 + _top.P3.蓝塔位置 / 100 < 4) return;
            _top.P3.红蓝塔方位记录 = true;
        }
        void AddTowerParam(ref int towerParam, int region)
        {
            towerParam += region * (towerParam > 0 ? 1 : 10);
            towerParam += 100;
        }
    }

    [ScriptMethod(name: "P3A_你好世界_初始目的地标注", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(31599)$"],
        userControl: true)]
    public async void P3A_你好世界_初始目的地标注(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 3) return;

        //  分摊后拉远 -> 分摊 -> 大圈后靠近 -> 大圈 ->
        const int STATE_REMOTE_BREAK = 0;
        const int STATE_STACK = 1;
        const int STATE_LOCAL_BREAK = 2;
        const int STATE_DEFAMATION = 3;

        if (!await WaitUntilConditions([
            () => _top.P3.你好世界轮数记录,
            () => _top.P3.红蓝塔方位记录
        ], timeoutMs: 10000)) return;
        if (_top.当前阶段 != 3) return;

        const float REMOTE_OUT = 11.5f;
        const float STACK_OUT = 12f;
        const float DEFAMATION_OUT = 15f;
        const float LOCAL_OUT = 14f;

        const float REMOTE_CLOSE_DEG = 30f;
        const float STACK_CLOSE_DEG = 20f;
        const float DEFAMATION_CLOSE_DEG = 0f;
        const float LOCAL_CLOSE_DEG = -30f;

        try
        {
            // 计算玩家当前状态（0:远线, 1:分摊, 2:近线, 3:大圈）
            var myState = (_pd.GetRankOfKey(sa.GetMyIndex()) / 2 + _top.P3.你好世界轮数 - 1 + 4) % 4;
            sa.DebugMsg($"玩家当前状态：{myState}，0分摊远线，1分摊塔，2大圈近线，3大圈塔");
            sa.DebugMsg($"红塔位置：{_top.P3.红塔位置}，蓝塔位置：{_top.P3.蓝塔位置}，大圈是红塔 {_top.P3.大圈是红塔}");

            int defamationTower = _top.P3.大圈是红塔 ? _top.P3.红塔位置 : _top.P3.蓝塔位置;
            int stackTower = _top.P3.大圈是红塔 ? _top.P3.蓝塔位置 : _top.P3.红塔位置;
            var (towerPos, baseAngle, extend, prefix) = GetStateConfig(myState, defamationTower, stackTower);
            DrawDestinationMarks(sa, towerPos, baseAngle, extend, prefix, _top.P3.你好世界轮数);
            sa.Method.TextInfo(prefix, 5000);
        }
        finally
        {
            _top.P3.红蓝塔方位记录 = false;
        }

        return;

        (int towerPos, float baseAngle, float extend, string prefix) GetStateConfig(
            int state, int defamationTower, int stackTower)
        {
            return state switch
            {
                STATE_DEFAMATION   => (defamationTower, DEFAMATION_CLOSE_DEG, DEFAMATION_OUT, $"大圈【{(_top.P3.大圈是红塔 ? "红" : "蓝")}】塔内"),
                STATE_REMOTE_BREAK => (stackTower,      REMOTE_CLOSE_DEG,     REMOTE_OUT,     $"远线【{(_top.P3.大圈是红塔 ? "蓝" : "红")}】塔间分摊"),
                STATE_STACK        => (stackTower,      STACK_CLOSE_DEG,      STACK_OUT,      $"分摊【{(_top.P3.大圈是红塔 ? "蓝" : "红")}】塔内"),
                STATE_LOCAL_BREAK  => _top.P3.你好世界轮数 == 4 
                                    ? (stackTower,      REMOTE_CLOSE_DEG,     REMOTE_OUT,     $"近线第四轮【{(_top.P3.大圈是红塔 ? "蓝" : "红")}】塔间分摊") // 第4轮的近线使用远线
                                    : (defamationTower, LOCAL_CLOSE_DEG,      LOCAL_OUT,      $"近线【{(_top.P3.大圈是红塔 ? "红" : "蓝")}】塔外分散"), // 其他轮次使用大圈塔
                _ => throw new ArgumentException($"未知状态: {state}")
            };
        }

        void DrawDestinationMarks(ScriptAccessory sa, int towerPos, float baseAngle, 
            float extend, string prefix, int round)
        {
            // 判断第一个塔是否记录在个位（true:个位, false:十位）
            // bool isFirstAtDigitOne = towerPos.GetDecimalDigit(1) < towerPos.GetDecimalDigit(2);
            // 两者之差为±2或±6，当相减结果为-2或6时，个位数代表的塔方位为第一枚，逆时针转动2后为第二枚
            bool isFirstAtDigitOne = Math.Abs(2 - (towerPos.GetDecimalDigit(1) - towerPos.GetDecimalDigit(0))) == 4;
            float direction = isFirstAtDigitOne ? 1f : -1f;

            for (int i = 1; i <= 2; i++)
            {
                float offsetAngle = baseAngle * direction * (i == 1 ? 1f : -1f);
                int region = towerPos.GetDecimalDigit(2 - i);

                Vector3 basePos = new Vector3(100, 0, 100 + extend);
                float rotateRad = (region * 45f + offsetAngle).DegToRad();
                Vector3 pos = basePos.RotateAndExtend(Center, rotateRad);

                sa.DebugMsg($"绘制 第{round}轮 {prefix}");
                var dp = sa.DrawCircle(pos, 0, 10000, $"P3A_你好世界_初始目的地标注_R{round}_{prefix}{i}", 0.5f, sa.Data.DefaultSafeColor, draw: false);
                dp.Color = sa.Data.DefaultSafeColor.WithW(2f);
                sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Circle, dp);
            }
        }
    }

    [ScriptMethod(name: "P3A_你好世界_大圈与近线传毒标注", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3158[34])$", "TargetIndex:1"],
        userControl: true, suppress: 500)]
    public void P3A_你好世界_大圈与近线传毒标注(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 3) return;

        //  分摊后拉远 -> 分摊 -> 大圈后靠近 -> 大圈 ->
        const int STATE_REMOTE_BREAK = 0;
        const int STATE_STACK = 1;
        const int STATE_LOCAL_BREAK = 2;
        const int STATE_DEFAMATION = 3;

        // 计算玩家当前状态（0:远线, 1:分摊, 2:近线, 3:大圈）
        var myState = (_pd.GetRankOfKey(sa.GetMyIndex()) / 2 + _top.P3.你好世界轮数 - 1 + 4) % 4;
        var myPos = sa.Data.MyObject.Position;

        // 大圈标注八方点
        if (myState == STATE_DEFAMATION)
        {
            var targetPos = GetDefamationPosition();
            sa.DrawGuidance(targetPos, 0, 5000, $"P3A_你好世界_大圈标注_R{_top.P3.你好世界轮数}_{myState}", sa.Data.DefaultSafeColor);
            return;
        }

        // 近线标注大圈传毒
        if (myState == STATE_LOCAL_BREAK)
        {
            if (_top.P3.你好世界轮数 == 4) return;
            var target = GetDefamationPlayer(sa);
            sa.DrawGuidance(target, 0, 5000, $"P3A_你好世界_近线标注_R{_top.P3.你好世界轮数}_{myState}", sa.Data.DefaultSafeColor);
        }

        // 本地方法：获取大圈应去的塔位置
        Vector3 GetDefamationPosition()
        {
            var towerRegion = _top.P3.大圈是红塔 ? _top.P3.红塔位置 : _top.P3.蓝塔位置;
            var towerRegion1 = towerRegion.GetDecimalDigit(1);
            var towerRegion2 = towerRegion.GetDecimalDigit(0);

            var pos1 = new Vector3(100, 0, 114).RotateAndExtend(Center, towerRegion1 * 45f.DegToRad());
            var pos2 = new Vector3(100, 0, 114).RotateAndExtend(Center, towerRegion2 * 45f.DegToRad());

            return Vector3.Distance(myPos, pos1) < Vector3.Distance(myPos, pos2) ? pos1 : pos2;
        }

        uint GetDefamationPlayer(ScriptAccessory sa)
        {
            var defamationPlayers = 0;
            for (int i = 0; i < 8; i++)
            {
                var playerState = (_pd.GetRankOfKey(i) / 2 + _top.P3.你好世界轮数 - 1 + 4) % 4;
                if (playerState != STATE_DEFAMATION) continue;
                defamationPlayers += 100 + (defamationPlayers > 0 ? i * 10 : i);
                if (defamationPlayers > 200) break;
            }

            var player1 = sa.Data.PartyList[defamationPlayers.GetDecimalDigit(0)];
            var player2 = sa.Data.PartyList[defamationPlayers.GetDecimalDigit(1)];

            var pos1 = sa.GetById(player1).Position;
            var pos2 = sa.GetById(player2).Position;

            return Vector3.Distance(myPos, pos1) < Vector3.Distance(myPos, pos2) ? player1 : player2;
        }
    }

    [ScriptMethod(name: "P3A_你好世界_轮数记录状态重置", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3158[34])$", "TargetIndex:1"],
        userControl: Debugging, suppress: 500)]
    public void P3A_你好世界_轮数记录状态重置(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 3) return;
        sa.Method.RemoveDraw($"P3A_你好世界_初始目的地标注_R{_top.P3.你好世界轮数}.*");
        _top.P3.你好世界轮数记录 = false;
    }

    [ScriptMethod(name: "P3A_你好世界_大圈与近线传毒标注删除", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(3526|3429)$"], userControl: Debugging)]
    public void P3A_你好世界_大圈与近线传毒标注删除(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 3) return;

        // 当且仅当自身周围发身传毒事件才删除
        var myPos = sa.Data.MyObject.Position;
        var targetPos = sa.GetById(ev.TargetId).Position;
        if (Vector3.Distance(myPos, targetPos) > 5f) return;

        sa.Method.RemoveDraw($"P3A_你好世界_近线标注_R{_top.P3.你好世界轮数}.*");
        sa.Method.RemoveDraw($"P3A_你好世界_大圈标注_R{_top.P3.你好世界轮数}.*");
    }

    [ScriptMethod(name: "P3A_你好世界_小钢铁", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(3435|3528)$"], userControl: true)]
    public void P3A_你好世界_小钢铁(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 3) return;
        sa.DrawCircle(ev.TargetId, 2500, 10000, $"P3A_你好世界_小钢铁_{ev.TargetId}", 5f, sa.Data.DefaultDangerColor);
    }

    [ScriptMethod(name: "P3A_你好世界_小钢铁删除", eventType: EventTypeEnum.StatusRemove, eventCondition: ["StatusID:regex:^(3435|3528)$"], userControl: Debugging)]
    public void P3A_你好世界_小钢铁删除(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 3) return;
        sa.Method.RemoveDraw($"P3A_你好世界_小钢铁_{ev.TargetId}");
    }

    #endregion P3A 你好世界

    #region P3B 小电视

    [ScriptMethod(name: "P3B_小电视_分P", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31588"], userControl: Debugging)]
    public void P3B_转场_分P(Event ev, ScriptAccessory sa)
    {
        // 使用严重错误读条提前进入小电视
        _top.当前阶段 = 3.1;
        _pd.Init("P3B小电视");
        _pd.AddPriorities([2, 3, 1, 7, 4, 5, 6, 7]);
    }

    [ScriptMethod(name: "P3B_小电视_记录头标", eventType: EventTypeEnum.Marker, eventCondition: ["Operate:Add", "Id:regex:^(0[12345678])$"],
        userControl: Debugging)]
    public void P3B_小电视_记录头标(Event ev, ScriptAccessory sa)
    {
        // 取攻击12345、锁链123
        if (_top.当前阶段 != 3.1) return;

        lock (_pd)
        {
            var mark = ev.Id0();
            var tidx = sa.GetPlayerIdIndex((uint)ev.TargetId);
            var targetJob = sa.GetPlayerJobByIndex(tidx);
            sa.DebugMsg($"检测到{targetJob} 被标 ev.Id {mark}");
            _pd.AddActionCount();
            var pdVal = mark switch
            {
                0x01 => 10,    // 攻击1
                0x02 => 20,    // 攻击2
                0x03 => 30,    // 攻击3
                0x04 => 40,    // 攻击4
                0x05 => 50,    // 攻击5
                0x06 => 110,   // 锁链1
                0x07 => 120,   // 锁链2
                0x08 => 130,   // 锁链3
                _ => 0
            };
            _pd.AddPriority(tidx, pdVal);
            if (_pd.ActionCount != 8) return;
            sa.DebugMsg($"P3B_小电视_记录头标：头标记录完毕");
            sa.DebugMsg($"{_pd.ShowPriorities()}");
            _top.P3.小电视头标记录 = true;   // 头标记录
        }
    }

    [ScriptMethod(name: "P3B_小电视_光头扫描方向记录", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(3159[56])$"],
        userControl: Debugging)]
    public void P3B_小电视_光头扫描方向记录(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 3.1) return;
        const uint CANNON_RIGHT = 31595;
        _top.P3.光头小电视方向打右 = ev.ActionId == CANNON_RIGHT;
        _top.P3.光头扫描方向记录 = true;
    }

    [ScriptMethod(name: "P3B_小电视_钢铁范围", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(3159[56])$"],
        userControl: true)]
    public void P3B_小电视_钢铁范围(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 3.1) return;
        foreach (var member in sa.Data.PartyList)
            sa.DrawCircle(member, 4000, 6000, $"P3B_小电视_钢铁范围", 7f, sa.Data.DefaultDangerColor);
    }

    [ScriptMethod(name: "P3B_小电视_指路", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(345[23])$"],
        userControl: true, suppress: 1000)]
    public async void P3B_小电视_指路(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 3.1) return;
        var runId = _runId;
        var hasMarker = await WaitUntilConditions([() => _top.P3.小电视头标记录], timeoutMs: 2500);
        if (runId != _runId || _top.当前阶段 != 3.1) return;
        if (!hasMarker)
        {
            sa.DebugMsg($"未在一定时间内检测到头标，启用HTDH优先级排列");
            for (int i = 0; i < sa.Data.PartyList.Count; i++)
            {
                var obj = sa.GetById(sa.Data.PartyList[i]);
                if (obj is null) continue;
                if (!((IBattleChara)obj).HasStatusAny([3452, 3453])) continue;
                _pd.AddPriority(i, 100);
            }
        }
        if (!await WaitUntilConditions([() => _top.P3.光头扫描方向记录], timeoutMs: 10000)) return;
        if (_top.当前阶段 != 3.1) return;

        // 打右左安全，攻1-5，锁1-3
        List<Vector3> staticPos =
        [
            new(99.0f, 0, 91.0f), new(110.0f, 0, 100.0f), new(118.0f, 0, 100.0f), new(99.0f, 0, 109.0f), new(99.0f, 0, 119.0f),
            new(93.0f, 0, 82.0f), new(86.0f, 0, 92.5f), new(86.0f, 0, 107.5f)
        ];

        var myRank = _pd.GetRankOfKey(sa.GetMyIndex());
        var myPos = staticPos[myRank];
        if (!_top.P3.光头小电视方向打右 && myRank is 0 or 3 or 4 or 5)
            myPos = myPos.FoldPointHorizon(Center.X);
        sa.DrawGuidance(myPos, 0, 10000, $"P3B_小电视_指路", sa.Data.DefaultSafeColor);
    }

    [ScriptMethod(name: "P3B_小电视_面向计算", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(345[23])$"], userControl: Debugging)]
    public async void P3B_小电视_面向计算(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 3.1) return;
        var runId = _runId;
        if (ev.TargetId != sa.Data.Me) return;
        const uint PLAYER_CANNON_RIGHT = 3452;

        if (!await WaitUntilConditions([() => _top.P3.光头扫描方向记录], timeoutMs: 10000)) return;
        if (_top.当前阶段 != 3.1) return;
        await WaitUntilConditions([() => _top.P3.小电视头标记录], timeoutMs: 3000);
        if (runId != _runId || _top.当前阶段 != 3.1) return;

        int myBindRank = _pd.GetRankOfKey(sa.GetMyIndex()) - 5;
        if (myBindRank < 0) return;

        // 基于光头扫右，玩家扫右
        var faceRegion = myBindRank switch
        {
            0 => 0,     // 锁1朝下
            1 => 3,     // 锁2朝左
            2 => 1,     // 锁3朝右
            _ => -1
        };
        if (faceRegion < 0) return;
        faceRegion += (ev.StatusId != PLAYER_CANNON_RIGHT ? 2 : 0) + (myBindRank == 0 && !_top.P3.光头小电视方向打右 ? 2 : 0);

        _top.P3.小电视玩家面向 = (faceRegion + 4) % 4;
        _top.P3.小电视玩家面向记录 = true;
    }

    [ScriptMethod(name: "P3B_小电视_面向箭头辅助绘图", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(345[23])$"], userControl: true)]
    public async void P3B_小电视_面向箭头辅助(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 3.1) return;
        if (ev.TargetId != sa.Data.Me) return;

        if (!await WaitUntilConditions([() => _top.P3.小电视玩家面向记录], timeoutMs: 10000)) return;
        if (_top.当前阶段 != 3.1) return;
        DrawFacingArrow(sa, _top.P3.小电视玩家面向, false, "P3B_小电视_面向箭头辅助_自身");
        DrawFacingArrow(sa, _top.P3.小电视玩家面向, true,  "P3B_小电视_面向箭头辅助_正确面向");
        return;

        void DrawFacingArrow(ScriptAccessory sa, int dir, bool isSupport, string name)
        {
            var dp = sa.DrawLine(sa.Data.Me, 0, 0, 10000, name,
                isSupport ? dir * 90f.DegToRad() : 0, 1f, 4.5f,
                (isSupport) ? sa.Data.DefaultSafeColor : sa.Data.DefaultDangerColor, draw: false);
            dp.FixRotation = isSupport;
            sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Arrow, dp);
        }
    }

    [ScriptMethod(name: "*P3B_小电视_自动面向辅助", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(3159[56])$"], userControl: true)]
    public async void P3B_小电视_自动面向辅助(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 3.1) return;
        if (!SpecialMode) return;

        // 1. 判断进入条件
        if (!await WaitUntilConditions([() => _top.P3.小电视玩家面向记录], timeoutMs: 10000)) return;
        if (_top.当前阶段 != 3.1) return;
        int myBindRank = _pd.GetRankOfKey(sa.GetMyIndex()) - 5;
        if (myBindRank < 0) return;

        var myObject = sa.Data.MyObject;
        if (myObject == null) return;

        // 2. 设置正确面向
        int correctFaceDir = _top.P3.小电视玩家面向;
        sa.DebugMsg($"小电视玩家面向应为 {correctFaceDir} ");
        float correctFaceRotation = correctFaceDir * 90f.DegToRad();

        // 3. 开启触发
        _top.P3.小电视面向辅助Framework = sa.Method.RegistFrameworkUpdateAction(Action);
        return;

        void Action()
        {
            var myRotation = myObject.Rotation;
            var rotationDiff = MathF.Abs(myRotation.GetDiffRad(correctFaceRotation));
            if (!sa.IsMoving() && rotationDiff > 0.1f && (DateTime.Now - _top.P3.小电视面向辅助触发时间).TotalMilliseconds > 250)
            {
                _top.P3.小电视面向辅助触发时间 = DateTime.Now;
                sa.SetRotation(myObject, correctFaceRotation);
            }
        }
    }

    [ScriptMethod(name: "P3B_小电视_处理结束", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3159[56])$"],
        userControl: Debugging)]
    public void P3B_小电视_处理结束(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 3.1) return;
        _top.P3.小电视头标记录 = false;
        _top.P3.光头扫描方向记录 = false;
        _top.P3.小电视玩家面向记录 = false;
        sa.Method.RemoveDraw($"P3B_小电视.*");
        sa.Method.UnregistFrameworkUpdateAction(_top.P3.小电视面向辅助Framework);
    }

    #endregion P3B 小电视

    private class P3StateParams
    {
        public ulong BossId = 0;
        public int 你好世界轮数 = 0;

        public int 红塔位置 = 0;
        public int 蓝塔位置 = 0;
        public bool 大圈是红塔 = false;
        public bool 光头小电视方向打右 = false;
        public int 小电视玩家面向 = 0;

        public volatile bool 红蓝塔方位记录;
        public volatile bool 你好世界轮数记录;
        public volatile bool 小电视头标记录;
        public volatile bool 光头扫描方向记录;
        public volatile bool 小电视玩家面向记录;

        public string 小电视面向辅助Framework = "";
        public DateTime 小电视面向辅助触发时间 = DateTime.MinValue;

        public void Reset(ScriptAccessory sa)
        {
            BossId = 0;
            你好世界轮数 = 0;
            红塔位置 = 0;
            蓝塔位置 = 0;
            大圈是红塔 = false;
            光头小电视方向打右 = false;

            小电视玩家面向 = 0;
            小电视面向辅助触发时间 = DateTime.MinValue;
            sa.Method.UnregistFrameworkUpdateAction(小电视面向辅助Framework);
            小电视面向辅助Framework = "";
        }

    }
}
