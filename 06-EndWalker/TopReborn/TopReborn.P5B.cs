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
        public readonly P5BStateParams P5B = new();
    }

    #region P5B 二运二传

    [ScriptMethod(name: "———————— 《P5B1 二运》 ————————", eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P5B1_二运_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P5B1_二运_分P", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:32788"],
        userControl: Debugging)]
    public void P5B1_二运_分P(Event ev, ScriptAccessory sa)
    {
        _top.当前阶段 = 5.2;

        _top.P5A.Reset(sa);

        ResetSupportUnitVisibility(sa);
        _pd.Init("P5二运");
        _pd.AddPriorities([0, 1, 2, 3, 4, 5, 6, 7]);    // 依职能顺序添加优先值
        sa.DebugMsg($"当前阶段为：{_top.当前阶段}");
    }

    [ScriptMethod(name: "P5B1_二运_获取男人位置", eventType: EventTypeEnum.PlayActionTimeline, eventCondition: ["Id:7747", "SourceDataId:15720"], userControl: Debugging)]
    public void P5B1_二运_获取男人位置(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.2) return;
        var region = ev.SourcePosition.GetRadian(Center).RadianToRegion(16, isDiagDiv: true);
        _top.P5B.男人方位 = region;
        sa.DebugMsg($"P5B1_二运_获取男人位置：{region} / 16");
    }

    [ScriptMethod(name: "P5B1_二运_获取远近线", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(342[78])$"], userControl: Debugging, suppress: 1000)]
    public void P5B1_二运_获取远近线(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.2) return;
        const uint MID_GLITCH = 3427, REMOTE_GLITCH = 3428;
        _top.P5B.协作程序是远线 = ev.StatusId == REMOTE_GLITCH;
        sa.DebugMsg($"记录下协作程序是 {(_top.P5B.协作程序是远线 ? "远" : "近")} 线");
    }

    [ScriptMethod(name: "P5B1_二运_获取八方头标", eventType: EventTypeEnum.Marker, eventCondition: ["Operate:Add", "Id:regex:^(0[1234678]|11|12)$"],
        userControl: Debugging)]
    public void P5B1_二运_获取八方头标(Event ev, ScriptAccessory sa)
    {
        // 取攻击1234、锁链123、大饼
        if (_top.当前阶段 != 5.2) return;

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
                0x06 => 80,   // 锁链1
                0x07 => 70,   // 锁链2
                0x08 => 60,   // 锁链3
                0x11 or 0x12 => 50,   // 方块/大饼
                _ => 0
            };
            _pd.AddPriority(tidx, pdVal);
            if (_pd.ActionCount != 8) return;
            sa.DebugMsg($"P5B1_二运_获取八方头标：头标记录完毕");
            sa.DebugMsg($"{_pd.ShowPriorities()}");
            _top.P5B.八方头标记录完毕 = true;   // 头标记录
        }
    }

    [ScriptMethod(name: "P5B1_二运_八方波动炮站位", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(31603)$"],
        userControl: true)]
    public async void P5B1_二运_八方波动炮站位(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.2) return;
        if (!await WaitUntilConditions([() => _top.P5B.八方头标记录完毕], timeoutMs: 10000)) return;
        if (_top.当前阶段 != 5.2) return;
        // 以男人方位为南，逆时针增加
        var myPriValRank = _pd.GetRankOfKey(sa.GetMyIndex());
        var myRegion = (_top.P5B.男人方位 + 1 + myPriValRank * 2) % 16;
        _top.P5B.玩家八方方位 = myRegion;
        sa.DebugMsg($"P5B1_二运_八方波动炮站位：玩家八方方位为 {myRegion} / 16");

        var basePos = new Vector3(100f, 0f, _top.P5B.协作程序是远线 ? 119.75f : 111.75f);
        var myExtend = myPriValRank switch
        {
            0 or 7 when !_top.P5B.协作程序是远线 => 1,
            1 or 6 when _top.P5B.协作程序是远线 => -1,
            _ => 0
        };
        var myPos = basePos.RotateAndExtend(Center, myRegion * 22.5f.DegToRad(), myExtend);
        sa.DrawGuidance(myPos, 0, 10000, $"P5B1_二运_八方波动炮站位", sa.Data.DefaultSafeColor);
    }

    [ScriptMethod(name: "P5B1_二运_八方波动炮结束", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(31603)$"],
        userControl: Debugging)]
    public void P5B1_二运_八方波动炮结束(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.2) return;
        sa.Method.RemoveDraw("P5B1_二运_八方波动炮站位");
        _top.P5B.八方头标记录完毕 = false;
        _top.当前阶段 = 5.21;
    }

    [ScriptMethod(name: "P5B1_二运_塔收集", eventType: EventTypeEnum.ObjectChanged, eventCondition: ["Operate:Add", "DataId:regex:^(201324[56])$"],
        userControl: Debugging)]
    public void P5B1_二运_塔收集(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.21) return;
        const uint DOUBLE_TOWER = 2013246;
        lock (_top.P5B.塔方位类型字典)
        {
            var isDoubleTower = ev.DataId() == DOUBLE_TOWER;
            var region = ev.SourcePosition.GetRadian(Center).RadianToRegion(16, isDiagDiv: true);
            _top.P5B.塔方位类型字典.TryAdd(region, isDoubleTower);
            sa.DebugMsg($"P5B1_二运_塔收集：方位 {region} 的 {(isDoubleTower ? "双" : "单")}人塔");

            if ((_top.P5B.塔方位类型字典.Count == 5 && _top.P5B.协作程序是远线) || (_top.P5B.塔方位类型字典.Count == 6 && !_top.P5B.协作程序是远线))
                _top.P5B.塔方位记录完毕 = true;
        }
    }

    [ScriptMethod(name: "P5B1_二运_踩塔击退点", eventType: EventTypeEnum.ObjectChanged, eventCondition: ["DataId:regex:^(201324[56])$"],
        userControl: true, suppress: 1000)]
    public async void P5B1_二运_踩塔击退点(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.21) return;
        if (!await WaitUntilConditions([() => _top.P5B.塔方位记录完毕])) return;
        _top.P5B.玩家踩塔方位 = _top.P5B.FindPlayerTower(sa);
        var basePos = new Vector3(100, 0, 102.5f);
        var rad = _top.P5B.玩家踩塔方位 * 22.5f.DegToRad();
        var myKnockBackPos = basePos.RotateAndExtend(Center, rad);
        sa.DrawGuidance(myKnockBackPos, 0, 10000, $"P5B1_二运_踩塔击退点", sa.Data.DefaultSafeColor);
        sa.DrawLine(Center, 0, 0, 10000, $"P5B1_二运_踩塔击退指引线", rad, 20f, 20f, sa.Data.DefaultSafeColor);

        // 适配 BBY 的标点节奏，提前进入二运后半
        _top.当前阶段 = 5.25;
        _pd.Init("P5二传");
        _pd.AddPriorities([0, 1, 2, 3, 4, 5, 6, 7]);    // 依职能顺序添加优先值
        sa.DebugMsg($"当前阶段为：{_top.当前阶段}");
    }

    [ScriptMethod(name: "P5B1_二运_踩塔位置提示", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(31534)$"],
        userControl: true, suppress: 1000)]
    public void P5B1_二运_踩塔位置提示(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.25) return;
        var text = _top.P5B.协作程序是远线 ? "站在场边将线拉长" : "站在塔中间";
        sa.Method.TextInfo(text, 3000);
    }

    [ScriptMethod(name: "P5B1_二运_踩塔击退后删除绘图", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(31534)$"],
        userControl: Debugging)]
    public void P5B1_二运_踩塔击退后删除绘图(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.25) return;
        sa.Method.RemoveDraw("P5B1_二运_踩塔.*");
        _top.P5B.塔方位记录完毕 = false;
    }

    [ScriptMethod(name: "P5B1_二运_塔消失转阶段（废弃）", eventType: EventTypeEnum.ObjectChanged, eventCondition: ["Operate:Remove", "DataId:regex:^(201324[56])$"],
        userControl: Debugging, suppress: 1000)]
    public void P5B1_二运_塔消失转阶段(Event ev, ScriptAccessory sa)
    {
        // if (_top.当前阶段 != 5.25) return;
        // _top.当前阶段 = 5.25;
        // _pd.Init("P5二传");
        // _pd.AddPriorities([0, 1, 2, 3, 4, 5, 6, 7]);    // 依职能顺序添加优先值
        // sa.DebugMsg($"当前阶段为：{_top.当前阶段}");
    }

    [ScriptMethod(name: "———————— 《P5B2 二传》 ————————", eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P5B2_二传_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P5B2_二传_获取转圈头标", eventType: EventTypeEnum.Marker, eventCondition: ["Operate:Add", "Id:regex:^(0[1234679]|10)$"],
        userControl: Debugging)]
    public void P5B2_二传_获取转圈头标(Event ev, ScriptAccessory sa)
    {
        // 取攻击1234、锁链12、禁止12
        if (_top.当前阶段 != 5.25) return;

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
                0x06 => 100,   // 锁链1
                0x07 => 110,   // 锁链2
                0x09 => 200,   // 禁止1
                0x10 => 210,   // 禁止2
                _ => 0
            };
            _pd.AddPriority(tidx, pdVal);
            if (_pd.ActionCount != 8) return;
            sa.DebugMsg($"P5B2_二传_获取转圈头标：头标记录完毕");
            sa.DebugMsg($"{_pd.ShowPriorities()}");
            _top.P5B.转圈头标记录完毕 = true;   // 头标记录
        }
    }

    [ScriptMethod(name: "P5B2_二传_获取女人位置与技能", eventType: EventTypeEnum.PlayActionTimeline, eventCondition: ["Id:7747", "SourceDataId:15720"], userControl: Debugging)]
    public void P5B2_二传_获取女人位置与技能(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.25) return;
        var region = ev.SourcePosition.GetRadian(Center).RadianToRegion(8, isDiagDiv: true);
        _top.P5B.女人方位 = region;
        _top.P5B.二传女人Id = ev.SourceId;
        var obj = sa.GetById(ev.SourceId);
        if (obj == null) return;
        var transId = sa.GetTransformationId(obj);
        sa.DebugMsg($"获得女人TransformationId为：{transId}");
        if (transId == null) return;

        const byte WOMAN_CROSS = 0, WOMAN_HOTWING = 4;
        _top.P5B.女人是十字外安全 = transId != WOMAN_HOTWING;

        sa.DebugMsg($"P5B2_二传_获取女人位置与技能：{region} / 8，{(_top.P5B.女人是十字外安全 ? "十字外安全" : "辣翅内安全")}");
        _top.P5B.女人技能记录完毕 = true;
    }

    [ScriptMethod(name: "P5B2_二传_获取圆环旋转方向", eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:regex:^(009[CD])$"], userControl: Debugging)]
    public void P5B2_二传_获取圆环旋转方向(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.25) return;
        const int ICON_ROTATE_CW  = 156;   // 009C
        _top.P5B.圆环是顺时针 = ev.Id0() == ICON_ROTATE_CW;
        sa.DebugMsg($"P5B2_二传_获取圆环旋转方向：{(_top.P5B.圆环是顺时针 ? "顺" : "逆")}时针");
        _top.P5B.圆环方向记录完毕 = true;
    }

    [ScriptMethod(name: "P5B2_二传_圆环直线与起跑位置", eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:regex:^(009[CD])$"], userControl: true)]
    public async void P5B2_二传_圆环直线与起跑位置(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.25) return;
        if (!await WaitUntilConditions([
            () => _top.P5B.圆环方向记录完毕,
            () => _top.P5B.女人技能记录完毕,
            () => _top.P5B.转圈头标记录完毕
        ])) return;

        // 女人方位边缘，逆时针22.5deg，为禁1、禁2、攻1起跑点；中心镜像过去，是其余人起跑点
        var startPos = new Vector3(100, 0, 119.5f).RotateAndExtend(Center,
            _top.P5B.女人方位 * 45f.DegToRad() + (_top.P5B.圆环是顺时针 ? 22.5f : -22.5f).DegToRad());

        var myPriValRank = _pd.GetRankOfKey(sa.GetMyIndex());
        if (myPriValRank is 1 or 2 or 3 or 4 or 5)
            startPos = startPos.PointCenterSymmetry(Center);
        sa.DrawGuidance(startPos, 0, 10000, $"P5B2_二传_圆环直线与起跑位置_起跑位置", sa.Data.DefaultSafeColor);

        var dp = sa.DrawRect(ev.SourceId, 0, 10000, $"P5B2_二传_圆环直线与起跑位置_圆环直线", 0, 12, 50, sa.Data.DefaultDangerColor);
        sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Straight, dp);
    }

    [ScriptMethod(name: "P5B2_二传_获得圆环Id", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(31631)$"], userControl: Debugging)]
    public void P5B2_二传_获得圆环Id(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.25) return;
        _top.P5B.圆环Id = ev.SourceId;
    }

    [ScriptMethod(name: "P5B2_二传_圆环释放第一条", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(31631)$", "TargetIndex:1"], userControl: Debugging)]
    public void P5B2_二传_圆环释放第一条(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.25) return;

        _top.P5B.圆环方向记录完毕 = false;
        _top.P5B.女人技能记录完毕 = false;
        _top.P5B.转圈头标记录完毕 = false;

        sa.Method.RemoveDraw($"P5B2_二传_圆环直线与起跑位置_圆环直线");
        sa.Method.RemoveDraw($"P5B2_二传_圆环直线与起跑位置_起跑位置");
    }

    [ScriptMethod(name: "P5B2_二传_圆环攻击绘图", eventType: EventTypeEnum.ActionEffect,
        eventCondition: ["ActionId:regex:^(31631)$", "TargetIndex:1"], userControl: true)]
    public void P5B2_二传_圆环攻击绘图(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.25) return;

        for (int i = 0; i < 13; i++)
        {
            var rotation = _top.P5B.女人方位 * 45f.DegToRad() + (i + 1) * 9f.DegToRad() * (_top.P5B.圆环是顺时针 ? -1 : 1);
            var dp = sa.DrawRect(Center, 0, 10000, $"P5B2_二传_圆环攻击绘图{i}", rotation, 10, 60, sa.Data.DefaultDangerColor, draw: false);
            dp.Color = sa.Data.DefaultDangerColor.WithW(0.25f);
            sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Straight, dp);
        }
    }

    [ScriptMethod(name: "P5B2_二传_圆环攻击绘图删除", eventType: EventTypeEnum.ActionEffect,
        eventCondition: ["ActionId:regex:^(31632)$", "TargetIndex:1"], userControl: Debugging)]
    public void P5B2_二传_圆环攻击绘图删除(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.25) return;
        sa.Method.RemoveDraw($"^(P5B2_二传_圆环攻击绘图{_top.P5B.圆环攻击次数})$");
        _top.P5B.圆环攻击次数++;
    }

    [ScriptMethod(name: "P5B2_二传_女人攻击范围绘图", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(31631)$", "TargetIndex:1"], userControl: true)]
    public void P5B2_二传_女人攻击范围绘图(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.25) return;
        if (_top.P5B.女人是十字外安全)
        {
            var dp1 = sa.DrawRect(_top.P5B.二传女人Id, 0, 5500, $"P5B2_二传_女人攻击范围_女十字1", 0, 10, 60, sa.Data.DefaultDangerColor, draw: false);
            var dp2 = sa.DrawRect(_top.P5B.二传女人Id, 0, 5500, $"P5B2_二传_女人攻击范围_女十字2", float.Pi / 2, 10, 60, sa.Data.DefaultDangerColor, draw: false);
            dp1.Color = sa.Data.DefaultDangerColor.WithW(2.5f);
            dp2.Color = sa.Data.DefaultDangerColor.WithW(2.5f);
            sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Straight, dp1);
            sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Straight, dp2);
        }
        else
        {
            var dp3 = sa.DrawDonut(_top.P5B.二传女人Id, 0, 5500, $"P5B2_二传_女人攻击范围_女辣翅", 60, 8, sa.Data.DefaultDangerColor, draw: false);
            dp3.Color = sa.Data.DefaultDangerColor.WithW(2.5f);
            sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.HotWing, dp3);
        }
    }

    [ScriptMethod(name: "P5B2_二传_穿入或停留提示", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(31631)$", "TargetIndex:1"], userControl: true)]
    public void P5B2_二传_穿入或停留提示(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.25) return;
        var text = _top.P5B.女人是十字外安全 ? "停停停" : "穿穿穿";
        sa.Method.TextInfo(text, 1500, true);
    }

    [ScriptMethod(name: "*P5B2_二传_女人十字暂时移除大圆环", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(31631)$", "TargetIndex:1"], userControl: true)]
    public void P5B2_二传_女人十字暂时移除大圆环(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.25) return;
        if (!SpecialMode) return;
        if (!_top.P5B.女人是十字外安全) return;
        sa.DebugMsg($"女人是十字，暂时移除大圆环");
        sa.WriteVisible(sa.GetById(_top.P5B.圆环Id), false);
    }

    [ScriptMethod(name: "P5B2_二传_女人释放技能", eventType: EventTypeEnum.ActionEffect,
        eventCondition: ["ActionId:regex:^(3153[123])$", "TargetIndex:1"], userControl: Debugging, suppress: 1000)]
    public void P5B2_二传_女人释放技能(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.25) return;
        _top.P5B.女人十字辣翅释放完毕 = true;
        sa.Method.RemoveDraw($"P5B2_二传_女人攻击范围.*");
        if (!_top.P5B.女人是十字外安全) return;
        sa.Method.TextInfo("穿穿穿", 1500, true);
        if (!SpecialMode) return;
        sa.WriteVisible(sa.GetById(_top.P5B.圆环Id), true);
    }

    [ScriptMethod(name: "P5B2_二传_指路", eventType: EventTypeEnum.ActionEffect,
        eventCondition: ["ActionId:regex:^(3153[123])$", "TargetIndex:1"], userControl: true, suppress: 1000)]
    public async void P5B2_二传_指路(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.25) return;
        if (!await WaitUntilConditions([() => _top.P5B.女人十字辣翅释放完毕])) return;

        var myPriValRank = _pd.GetRankOfKey(sa.GetMyIndex());
        const int ATK1 = 0, ATK2 = 1, ATK3 = 2, ATK4 = 3;
        const int BIND1 = 4, BIND2 = 5, STOP1 = 6, STOP2 = 7;

        var myBasePos = myPriValRank switch
        {
            ATK1 => new Vector3(80.5f, 0, 100f),
            ATK2 => new Vector3(119.5f, 0, 100f),
            ATK3 => new Vector3(98f, 0, 89f),
            ATK4 => new Vector3(94.74f, 0, 81.74f),
            BIND1 => new Vector3(110f, 0, 100f),
            BIND2 => new Vector3(105.26f, 0, 81.74f),
            STOP1 => new Vector3(111.34f, 0, 116.22f),
            STOP2 => new Vector3(88.66f, 0, 116.22f),
        };

        if (!_top.P5B.圆环是顺时针 && myPriValRank is ATK1 or ATK2 or BIND1)
            myBasePos = myBasePos.FoldPointHorizon(Center.X);

        var rotation = _top.P5B.女人方位 * 45f.DegToRad();
        var safePos = myBasePos.RotateAndExtend(Center, rotation);
        sa.DrawGuidance(safePos, 0, 10000, $"P5B2_二传_指路", sa.Data.DefaultSafeColor);
    }

    [ScriptMethod(name: "P5A2_二传_处理结束", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(31625|33040)$"],
        userControl: Debugging)]
    public void P5A2_二传_处理结束(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.25) return;
        sa.Method.RemoveDraw("P5B2_二传.*");
        _top.P5B.女人十字辣翅释放完毕 = false;
    }

    #endregion 二运二传

    private class P5BStateParams
    {
        public bool 协作程序是远线 = false;
        public int 男人方位 = 0;
        public int 玩家八方方位 = 0;
        public int 玩家踩塔方位 = 0;
        public Dictionary<int, bool> 塔方位类型字典 = new();    // 方位、是否是双人塔
        public volatile bool 八方头标记录完毕;
        public volatile bool 塔方位记录完毕;

        public int 女人方位 = 0;
        public bool 女人是十字外安全 = false;
        public bool 圆环是顺时针 = false;
        public ulong 圆环Id = 0;
        public ulong 二传女人Id = 0;
        public int 圆环攻击次数 = 0;
        public volatile bool 转圈头标记录完毕;
        public volatile bool 圆环方向记录完毕;
        public volatile bool 女人技能记录完毕;
        public volatile bool 女人十字辣翅释放完毕;

        public void Reset(ScriptAccessory sa)
        {
            协作程序是远线 = false;
            男人方位 = 0;
            玩家八方方位 = 0;
            玩家踩塔方位 = 0;
            塔方位类型字典 = new Dictionary<int, bool>();    // 方位、是否是双人塔

            女人方位 = 0;
            女人是十字外安全 = false;
            圆环是顺时针 = false;
            圆环Id = 0;
            二传女人Id = 0;
            圆环攻击次数 = 0;
        }

        public int FindPlayerTower(ScriptAccessory sa)
        {
            int[] towerRegionOffsets = [2, 1, -2, -1];

            int bestTower = -1;
            int highestScore = -1;

            foreach (int offset in towerRegionOffsets)
            {
                int region = (玩家八方方位 + offset + 16) % 16;
                if (!塔方位类型字典.TryGetValue(region, out bool isDoubleTower))
                    continue;
                sa.DebugMsg($"检测到 方位{region} 存在 {(isDoubleTower ? "双" : "单")}人塔");
                int score = 1 + (isDoubleTower ? 10 : 0);
                if (score <= highestScore) continue;
                highestScore = score;
                bestTower = region;
                if (isDoubleTower) break;
            }

            sa.DebugMsg($"玩家所需踩塔：{bestTower}");
            return bestTower;
        }
    }
}
