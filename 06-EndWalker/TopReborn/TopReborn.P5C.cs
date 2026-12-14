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
        public readonly P5CStateParams P5C = new();
    }

    #region P5C 三运三传

    [ScriptMethod(name: "———————— 《P5C1 三运》 ————————", eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P5C1_三运_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P5C1_三运_分P", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:32789"],
        userControl: Debugging)]
    public void P5C1_三运_分P(Event ev, ScriptAccessory sa)
    {
        _top.当前阶段 = 5.3;

        _top.P5B.Reset(sa);

        ResetSupportUnitVisibility(sa);
        _pd.Init("P5三运");
        _pd.AddPriorities([0, 1, 2, 3, 4, 5, 6, 7]);    // 依职能顺序添加优先值
        sa.DebugMsg($"当前阶段为：{_top.当前阶段}");
    }

    [ScriptMethod(name: "P5C1_三运_获取男女组合技", eventType: EventTypeEnum.PlayActionTimeline,
        eventCondition: ["Id:7747", "SourceDataId:regex:^(15721|15722)$"], userControl: Debugging)]
    public void P5C1_三运_获取男女组合技(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.3) return;
        const uint OMEGA_MALE = 15721, OMEGA_FEMALE = 15722, OMEGA_BALD = 14669;
        const byte MAN_CHARIOT = 0, MAN_DONUT = 4, WOMAN_CROSS = 0, WOMAN_HOTWING = 4;

        lock (_top.P5C.组合技记录)
        {
            if (_top.P5C.组合技记录.Count >= 6) return;
            var region = ev.SourcePosition.GetRadian(Center).RadianToRegion(4);
            IGameObject? obj = sa.GetById(ev.SourceId);
            if (obj == null) return;
            var transId = sa.GetTransformationId(obj);
            var dataId = obj.DataId;
            var isFirstRound = _top.P5C.组合技记录.Count < 2;

            var skillId = (dataId == OMEGA_FEMALE ? 8 : 0) + (transId == 4 ? 4 : 0) + region;
            _top.P5C.组合技记录.TryAdd(region, (skillId, isFirstRound));
            sa.DebugMsg($"在方位 {region} 有第 {(isFirstRound ? "一" : "二")} 轮技能，技能ID {skillId}");
            if (_top.P5C.组合技记录.Count != 4) return;
            _top.P5C.男女人组合技记录完毕 = true;
        }
    }

    [ScriptMethod(name: "P5C1_三运_获取光头组合技和安全点", eventType: EventTypeEnum.StartCasting,
        eventCondition: ["ActionId:regex:^(3164[34])$"], userControl: Debugging)]
    public async void P5C1_三运_获取光头组合技和安全点(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.3) return;
        const uint FRONT_FIRST = 31643, SIDE_FIRST = 31644;
        if (!await WaitUntilConditions([() => _top.P5C.男女人组合技记录完毕])) return;
        lock (_top.P5C.组合技记录)
        {
            if (_top.P5C.组合技记录.Count >= 6) return;
            // region已无所谓，随便取两个0~3以外的值
            var firstRoundSkillId = ev.ActionId == FRONT_FIRST ? 17 : 16;
            var secondRoundSkillId = ev.ActionId == FRONT_FIRST ? 16 : 17;
            _top.P5C.组合技记录.TryAdd(10, (firstRoundSkillId, true));
            _top.P5C.组合技记录.TryAdd(11, (secondRoundSkillId, false));
            sa.DebugMsg($"光头的第一轮技能Id：{firstRoundSkillId}");

            if (_top.P5C.组合技记录.Count != 6) return;
            _top.P5C.FindComboAttackSafePoint(sa);
            sa.DebugMsg($"组合技安全区地点为：{_top.P5C.组合技安全区[0]}, {_top.P5C.组合技安全区[1]}");

            _top.P5C.男女人组合技记录完毕 = false;
            _top.P5C.组合技安全区记录完毕 = true;
        }
    }

    [ScriptMethod(name: "*P5C1_三运_出现的男女人与光头缩小", eventType: EventTypeEnum.PlayActionTimeline,
        eventCondition: ["Id:7747", "SourceDataId:regex:^(15721|15722|14669)$"], userControl: true)]
    public void P5C1_三运_出现的男女人与光头缩小(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.3) return;
        if (!SpecialMode) return;
        var obj = sa.GetById(ev.SourceId);
        sa.ScaleModify(obj, 0.4f);
    }

    [ScriptMethod(name: "P5C1_三运_组合技攻击范围绘图", eventType: EventTypeEnum.StartCasting,
        eventCondition: ["ActionId:regex:^(3164[34])$"], userControl: true)]
    public async void P5C1_三运_组合技攻击范围绘图(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.3) return;
        if (!await WaitUntilConditions([() => _top.P5C.组合技安全区记录完毕])) return;

        foreach (var (region, (skillId, isFirstRound)) in _top.P5C.组合技记录)
            DrawComboSkillAttackRange(sa, region, skillId, isFirstRound, "第一轮");

        if (!await WaitUntilConditions([() => _top.P5C.第一段组合技结束], timeoutMs: 12000)) return;
        if (_top.当前阶段 != 5.3) return;
        sa.Method.RemoveDraw($"P5C1_三运_组合技攻击范围绘图_第一轮.*");

        foreach (var (region, (skillId, isFirstRound)) in _top.P5C.组合技记录)
            DrawComboSkillAttackRange(sa, region, skillId, !isFirstRound, "第二轮");

        return;

        void DrawComboSkillAttackRange(ScriptAccessory sa, int region, int skillId, bool draw, string prefix)
        {
            if (!draw) return;
            var skillType = skillId / 4;

            Vector3 ownerPos;
            float rotation;
            if (region < 4)
            {
                ownerPos = new Vector3(100, 0, 110).RotateAndExtend(Center, (45f + 90f * region).DegToRad());
                rotation = (225f + 90f * region).DegToRad();
            }
            else
            {
                ownerPos = new Vector3(100, 0, 100);
                rotation = skillId == 16 ? 90f.DegToRad() : 0f;
            }

            // skillType
            const int CHARIOT = 0, DONUT = 1, CROSS = 2, HOTWING = 3, FAN = 4;
            switch (skillType)
            {
                case DONUT:
                    sa.DrawDonut(ownerPos, 0, 12000, $"P5C1_三运_组合技攻击范围绘图_{prefix}_男月环", 40, 10, sa.Data.DefaultDangerColor);
                    break;
                case CHARIOT:
                    sa.DrawCircle(ownerPos, 0, 12000, $"P5C1_三运_组合技攻击范围绘图_{prefix}_男钢铁", 10, sa.Data.DefaultDangerColor);
                    break;
                case CROSS:
                    var dp1 = sa.DrawRect(ownerPos, 0, 12000, $"P5C1_三运_组合技攻击范围绘图_{prefix}_女十字1", rotation, 10, 60, sa.Data.DefaultDangerColor, draw: false);
                    var dp2 = sa.DrawRect(ownerPos, 0, 12000, $"P5C1_三运_组合技攻击范围绘图_{prefix}_女十字2", rotation + float.Pi / 2, 10, 60, sa.Data.DefaultDangerColor, draw: false);
                    sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Straight, dp1);
                    sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Straight, dp2);
                    break;
                case HOTWING:
                    var dp3 = sa.DrawDonut(ownerPos, 0, 12000, $"P5C1_三运_组合技攻击范围绘图_{prefix}_女辣翅", 60, 8, sa.Data.DefaultDangerColor, draw: false);
                    dp3.Rotation = rotation;
                    sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.HotWing, dp3);
                    break;
                case FAN:
                    sa.DrawFan(ownerPos, 0, 12000, $"P5C1_三运_组合技攻击范围绘图_{prefix}_光头刀1", 120f.DegToRad(), rotation, 20f, 0f, sa.Data.DefaultDangerColor);
                    sa.DrawFan(ownerPos, 0, 12000, $"P5C1_三运_组合技攻击范围绘图_{prefix}_光头刀2", 120f.DegToRad(), rotation + 180f.DegToRad(), 20f, 0f, sa.Data.DefaultDangerColor);
                    break;
            }
        }
    }

    [ScriptMethod(name: "P5C1_三运_安全点指路", eventType: EventTypeEnum.StartCasting,
        eventCondition: ["ActionId:regex:^(3164[34])$"], userControl: true)]
    public async void P5C1_三运_安全点指路(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.3) return;
        if (!await WaitUntilConditions([() => _top.P5C.组合技安全区记录完毕])) return;
        var (safePos1, hintString1) = GetSafePosOfComboSkill(_top.P5C.组合技安全区[0]);
        var (safePos2, hintString2) = GetSafePosOfComboSkill(_top.P5C.组合技安全区[1]);
        sa.Method.TextInfo($"{hintString1} -> {hintString2}", 4500, true);

        sa.DrawGuidance(safePos1, 0, 12000, $"P5C1_三运_安全点指路1", sa.Data.DefaultSafeColor);
        sa.DrawGuidance(safePos1, safePos2, 0, 12000, $"P5C1_三运_安全点指路1预备", sa.Data.DefaultDangerColor);

        if (!await WaitUntilConditions([() => _top.P5C.第一段组合技结束], timeoutMs: 12000)) return;
        if (_top.当前阶段 != 5.3) return;
        sa.Method.RemoveDraw($"P5C1_三运_安全点指路1.*");
        sa.DrawGuidance(safePos2, 0, 12000, $"P5C1_三运_安全点指路2", sa.Data.DefaultSafeColor);

        (Vector3, string) GetSafePosOfComboSkill(int safePosIdx)
        {
            var rotation = safePosIdx % 4 * 90f.DegToRad();
            var distance = (safePosIdx / 4) switch
            {
                0 => 4.5f,
                1 => 12f,
                2 => 19f,
                _ => 0,
            };

            var markHint = (safePosIdx % 4) switch
            {
                0 => "C",
                1 => "B",
                2 => "A",
                _ => "D",
            };

            var distanceHint = (safePosIdx / 4) switch
            {
                0 => "近",
                1 => "中",
                _ => "远",
            };

            var hintString = $"{markHint}{distanceHint}";
            return (new Vector3(100, 0, 100 + distance).RotateAndExtend(Center, rotation), hintString);
        }
    }

    [ScriptMethod(name: "P5C1_三运_第一段组合技结束", eventType: EventTypeEnum.ActionEffect,
        eventCondition: ["ActionId:regex:^(3152[56])$"], userControl: Debugging)]
    public void P5C1_三运_第一段组合技结束(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.3) return;
        _top.P5C.第一段组合技结束 = true;
    }

    [ScriptMethod(name: "P5C1_三运_前半运动会组合技结束", eventType: EventTypeEnum.ActionEffect,
        eventCondition: ["ActionId:regex:^(3160[78])$"], userControl: Debugging)]
    public void P5C1_三运_前半运动会组合技结束(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.3) return;
        sa.Method.RemoveDraw($"P5C1_三运.*");
        _top.P5C.第一段组合技结束 = false;
        _top.P5C.组合技安全区记录完毕 = false;
        _top.当前阶段 = 5.35;
    }

    [ScriptMethod(name: "———————— 《P5C2 三传》 ————————", eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P5C2_三传_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P5C2_三传_分P", eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: Debugging)]
    public void P5B2_三传_分P(Event ev, ScriptAccessory sa)
    {
        _top.当前阶段 = 5.35;
        sa.DebugMsg($"当前阶段为：{_top.当前阶段}");
    }

    [ScriptMethod(name: "P5C2_三传_获取三传头标", eventType: EventTypeEnum.Marker, eventCondition: ["Operate:Add", "Id:regex:^(0[1234679]|10)$"],
        userControl: Debugging)]
    public void P5C2_三传_获取三传头标(Event ev, ScriptAccessory sa)
    {
        // 取攻击1234、锁链12、禁止12
        if (_top.当前阶段 != 5.35) return;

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
            sa.DebugMsg($"P5C2_三传_获取三传头标：头标记录完毕");
            sa.DebugMsg($"{_pd.ShowPriorities()}");
            _top.P5C.三传头标记录完毕 = true;   // 头标记录
        }
    }

    [ScriptMethod(name: "P5C2_三传_光头扫描范围", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(3163[89])$"],
        userControl: true)]
    public async void P5C2_三传_光头扫描范围(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.35) return;
        if (!await WaitUntilConditions([() => _top.P5C.三传头标记录完毕], timeoutMs: 10000)) return;
        if (_top.当前阶段 != 5.35) return;
        var myPriValRank = _pd.GetRankOfKey(sa.GetMyIndex());
        var isSafe = myPriValRank >= 6;
        const uint CANNON_LEFT = 31639, CANNON_RIGHT = 31638;
        var rotation = (ev.ActionId == CANNON_RIGHT ? 90f : -90f).DegToRad();
        sa.DrawFan(Center, 0, 10000, $"P5C2_三传_光头扫描范围", float.Pi, rotation, 40, 0, (isSafe) ? sa.Data.DefaultSafeColor : sa.Data.DefaultDangerColor);
    }

    [ScriptMethod(name: "P5C2_三传_指路", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(3163[89])$"],
        userControl: true)]
    public async void P5C2_三传_指路(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.35) return;
        if (!await WaitUntilConditions([() => _top.P5C.三传头标记录完毕], timeoutMs: 10000)) return;
        if (_top.当前阶段 != 5.35) return;

        var myPriValRank = _pd.GetRankOfKey(sa.GetMyIndex());
        const int ATK1 = 0, ATK2 = 1, ATK3 = 2, ATK4 = 3;
        const int BIND1 = 4, BIND2 = 5, STOP1 = 6, STOP2 = 7;

        // 以欧米茄打上侧为准
        var safePos = myPriValRank switch
        {
            ATK1 => new Vector3(80.5f, 0, 100.5f),
            ATK2 => new Vector3(119.5f, 0, 100.5f),
            ATK3 => new Vector3(102f, 0, 111f),
            ATK4 => new Vector3(105.26f, 0f, 118.26f),
            BIND1 => new Vector3(90f, 0f, 100.5f),
            BIND2 => new Vector3(94.74f, 0f, 118.26f),
            STOP1 => new Vector3(90.8f, 0f, 90.8f),
            STOP2 => new Vector3(109.2f, 0f, 90.8f),
        };

        const uint CANNON_LEFT = 31639, CANNON_RIGHT = 31638;
        var rotation = (ev.ActionId == CANNON_LEFT ? 90f : -90f).DegToRad();
        safePos = safePos.RotateAndExtend(Center, rotation);
        sa.DrawGuidance(safePos, 0, 10000, $"P5C2_三传_指路", sa.Data.DefaultSafeColor);
    }

    [ScriptMethod(name: "P5C2_三传_欧米茄扫描结束三传结束", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3163[89])$"],
        userControl: Debugging)]
    public void P5C3_三传_欧米茄扫描结束三传结束(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.35) return;
        _top.P5C.三传头标记录完毕 = false;
        sa.Method.RemoveDraw($"P5C2_三传.*");
        _pd.Init("P5四传");
        _top.当前阶段 = 5.38;
        sa.DebugMsg($"当前阶段为：{_top.当前阶段}");
    }

    [ScriptMethod(name: "———————— 《P5C3 四传》 ————————", eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P5C3_四传_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P5C3_四传_获取四传头标", eventType: EventTypeEnum.Marker, eventCondition: ["Operate:Add", "Id:regex:^(0[1234679]|10)$"],
        userControl: Debugging)]
    public void P5C3_四传_获取四传头标(Event ev, ScriptAccessory sa)
    {
        // 取攻击1234、锁链12、禁止12
        if (_top.当前阶段 != 5.38) return;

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
            sa.DebugMsg($"P5C3_四传_获取四传头标：头标记录完毕");
            sa.DebugMsg($"{_pd.ShowPriorities()}");
            _top.P5C.四传头标记录完毕 = true;   // 头标记录
        }
    }

    [ScriptMethod(name: "P5C3_四传_蟑螂方位记录", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:32374"], userControl: Debugging)]
    public void P5C3_四传_蟑螂方位记录(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.38) return;

        _top.P5C.蟑螂Id = ev.SourceId;
        _top.P5C.蟑螂方位 = ev.SourcePosition.GetRadian(Center).RadianToRegion(4, isDiagDiv: true);
        sa.DebugMsg($"P5C3_四传_蟑螂方位记录：{_top.P5C.蟑螂方位} / 4");
        _top.P5C.蟑螂方位记录完毕 = true;
    }

    [ScriptMethod(name: "P5C3_四传_指路", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:32374"], userControl: true)]
    public async void P5C3_四传_指路(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.38) return;

        if (!await WaitUntilConditions([
            () => _top.P5C.蟑螂方位记录完毕,
            () => _top.P5C.四传头标记录完毕
        ])) return;

        var myPriValRank = _pd.GetRankOfKey(sa.GetMyIndex());
        const int ATK1 = 0, ATK2 = 1, ATK3 = 2, ATK4 = 3;
        const int BIND1 = 4, BIND2 = 5, STOP1 = 6, STOP2 = 7;

        // 以蟑螂方位在南为准
        var myBasePos = myPriValRank switch
        {
            ATK1 => new Vector3(119.5f, 0, 100f),
            ATK2 => new Vector3(80.5f, 0, 100f),
            ATK3 => new Vector3(98f, 0, 89f),
            ATK4 => new Vector3(94.74f, 0f, 81.74f),
            BIND1 => new Vector3(110f, 0f, 100f),
            BIND2 => new Vector3(105.26f, 0f, 81.74f),
            STOP1 => new Vector3(110.3f, 0f, 116.5f),
            STOP2 => new Vector3(89.7f, 0f, 116.5f),
        };

        var safePos = myBasePos.RotateAndExtend(Center, _top.P5C.蟑螂方位 * 90f.DegToRad());
        sa.DrawGuidance(safePos, 0, 10000, $"P5C3_四传_指路", sa.Data.DefaultSafeColor);
    }

    [ScriptMethod(name: "P5C3_四传_结束", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:32374"],
        userControl: Debugging)]
    public void P5C3_四传_结束(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.38) return;
        _top.当前阶段 = 5.39;
        _top.P5C.蟑螂方位记录完毕 = false;
        _top.P5C.四传头标记录完毕 = false;
        _top.P5C.Reset(sa);
        sa.Method.RemoveDraw($"P5.*");
    }

    [ScriptMethod(name: "P5C3_四传_接线范围", eventType: EventTypeEnum.Tether, eventCondition: ["Id:0059"],
        userControl: true)]
    public async void P5C3_四传_接线范围(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.38) return;
        var runId = _runId;

        if (!await WaitUntilConditions([
            () => _top.P5C.蟑螂方位记录完毕,
            () => _top.P5C.四传头标记录完毕
        ])) return;

        if (Interlocked.Exchange(ref _top.P5C.接线圈已创建, 1) != 0) return;
        var sourceId = _top.P5C.蟑螂Id;
        foreach (var member in sa.Data.PartyList)
        {
            var index = sa.GetPlayerIdIndex(member);
            if (!_pd.Entries.TryGetValue(index, out var entry) || entry.Value < 200) continue;
            sa.DrawCircle(member, 0, int.MaxValue, $"P5C3_四传_接线范围_线源{index}", 15, Vector4.Zero, update: dp =>
            {
                dp.Color = Vector4.Zero;
                if (runId != _runId || _top.当前阶段 != 5.38 || sa.GetById(member) is not IBattleChara player) return;
                var sources = sa.GetTetherSource(player, 0x59);
                if (sources.Count == 1 && sources[0] == sourceId) dp.Color = sa.Data.DefaultDangerColor;
            });
        }
    }

    #endregion 三运三传

    private class P5CStateParams
    {
        public Dictionary<int, (int, bool)> 组合技记录 = new();   // 方位、(技能类型、是不是第一轮)
        public volatile bool 男女人组合技记录完毕;
        public volatile bool 组合技安全区记录完毕;
        public volatile bool 第一段组合技结束;
        public int[] 组合技安全区 = [];

        public int 蟑螂方位 = 0;
        public ulong 蟑螂Id = 0;
        public int 接线圈已创建;
        public volatile bool 三传头标记录完毕;
        public volatile bool 四传头标记录完毕;
        public volatile bool 蟑螂方位记录完毕;


        // 0~3钢铁，4~7月环，8~11十字，12~15辣尾，16光头打左右，17光头打上下
        public Dictionary<int, List<bool>> 技能类型安全区字典 = new()    // 方位、技能类型
        {
            { 4, [true, true, false, false, true, true, false, false, false, false, false, false] },
            { 5, [false, true, true, false, false, true, true, false, false, false, false, false] },
            { 6, [false, false, true, true, false, false, true, true, false, false, false, false] },
            { 7, [true, false, false, true, true, false, false, true, false, false, false, false] },
            { 0, [false, false, true, true, false, false, true, true, true, true, true, true] },
            { 1, [true, false, false, true, true, false, false, true, true, true, true, true] },
            { 2, [true, true, false, false, true, true, false, false, true, true, true, true] },
            { 3, [false, true, true, false, false, true, true, false, true, true, true, true] },
            { 8, [false, false, false, false, false, false, true, true, false, false, true, true] },
            { 9, [false, false, false, false, true, false, false, true, true, false, false, true] },
            { 10, [false, false, false, false, true, true, false, false, true, true, false, false] },
            { 11, [false, false, false, false, false, true, true, false, false, true, true, false] },
            { 12, [true, true, true, true, false, false, false, false, false, false, false, false] },
            { 13, [true, true, true, true, false, false, false, false, false, false, false, false] },
            { 14, [true, true, true, true, false, false, false, false, false, false, false, false] },
            { 15, [true, true, true, true, false, false, false, false, false, false, false, false] },
            { 16, [true, false, true, false, true, false, true, false, true, false, true, false] },
            { 17, [false, true, false, true, false, true, false, true, false, true, false, true] }
        };
        public void Reset(ScriptAccessory sa)
        {
            蟑螂方位 = 0;
            蟑螂Id = 0;
            组合技记录 = new Dictionary<int, (int, bool)>();
            组合技安全区 = [];
        }

        public void FindComboAttackSafePoint(ScriptAccessory sa)
        {
            // 使用局部函数统一处理两轮逻辑，彻底消除重复代码
            // return (FindSafePointForRound(isFirstRound: true, sa), FindSafePointForRound(isFirstRound: false, sa));
            组合技安全区 = [FindSafePointForRound(isFirstRound: true, sa), FindSafePointForRound(isFirstRound: false, sa)];
        }

        private int FindSafePointForRound(bool isFirstRound, ScriptAccessory sa)
        {
            var roundSkills = 组合技记录.Where(kvp => kvp.Value.Item2 == isFirstRound).ToList();
            bool[] safePoints = new bool[12]; Array.Fill(safePoints, true);
            foreach (var (region, (skill, _)) in roundSkills)
            {
                sa.DebugMsg($"在方位{region}发现第{(isFirstRound ? "一" : "二")}轮技能{skill}");
                if (!技能类型安全区字典.TryGetValue(skill, out var skillSafeZones))
                {
                    sa.DebugMsg($"未知的组合技技能ID: {skill}");
                    continue;
                }
                for (int i = 0; i < 12; i++)
                    safePoints[i] &= skillSafeZones[i];
            }
            int safeIndex = Array.IndexOf(safePoints, true);
            sa.DebugMsg(safeIndex == -1
                    ? $"第{(isFirstRound ? "一" : "二")}轮未找到安全点"
                    : $"第{(isFirstRound ? "一" : "二")}轮安全点索引: {safeIndex}");

            return safeIndex;
        }
    }
}
