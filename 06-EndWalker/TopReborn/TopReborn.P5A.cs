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
        public readonly P5AStateParams P5A = new();
    }

    #region P5A 一运一传

    [ScriptMethod(name: "———————— 《P5A1 一运》 ————————", eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P5_一运_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P5_开场_分P", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31621"],
        userControl: Debugging)]
    public void P5_开场_分P(Event ev, ScriptAccessory sa)
    {
        _top.当前阶段 = 5.0;
    }

    [ScriptMethod(name: "P5A1_一运_分P", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31624"],
        userControl: Debugging)]
    public void P5A1_一运_分P(Event ev, ScriptAccessory sa)
    {
        _top.当前阶段 = 5.1;

        _top.P4.Reset(sa);

        ResetSupportUnitVisibility(sa);
        _pd.Init("P5一运");
        _pd.AddPriorities([0, 1, 2, 3, 4, 5, 6, 7]);    // 依职能顺序添加优先值
        sa.DebugMsg($"当前阶段为：{_top.当前阶段}");
    }

    [ScriptMethod(name: "P5A1_一运_眼睛激光", eventType: EventTypeEnum.EnvControl, eventCondition: ["DirectorId:800375AC", "Id:00020001"])]
    public void P5A1_一运_眼睛激光(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.1) return;
        var rot = ev.Index() - 1;
        var basePos = new Vector3(100, 0, 80);
        var eyePos = basePos.RotateAndExtend(Center, -45f.DegToRad() * rot);
        sa.DrawRect(eyePos, Center, 7500, 12500, "P5A1_一运_眼睛激光", 0, 16, 40, sa.Data.DefaultDangerColor);
    }

    [ScriptMethod(name: "P5A1_一运_眼睛激光删除", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31521"], userControl: Debugging)]
    public void P5A1_一运_眼睛激光删除(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.1) return;
        sa.Method.RemoveDraw($"P5A1_一运_眼睛激光");
    }

    [ScriptMethod(name: "P5A1_一运_远线记录", eventType: EventTypeEnum.Tether, eventCondition: ["Id:00C9"], userControl: Debugging)]
    public void P5A1_一运_远线记录(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.1) return;

        lock (_pd)
        {
            var targetId = ev.TargetId;
            var targetIdx = sa.GetPlayerIdIndex((uint)targetId);
            var sourceId = ev.SourceId;
            var sourceIdx = sa.GetPlayerIdIndex((uint)sourceId);
            var pdValMax = _pd.GetEntryAtRank(0, true).Value;

            // 添加优先级值前，先获得优先级字典内的最值（即检查是否添加过），将两组远线搭档分别+1000/+2000
            _pd.AddPriority(targetIdx, pdValMax >= 1000 ? 2000 : 1000);
            _pd.AddPriority(sourceIdx, pdValMax >= 1000 ? 2000 : 1000);

            _top.P5A.远线搭档记录 = true;
        }
    }

    [ScriptMethod(name: "P5A1_一运_记录头标", eventType: EventTypeEnum.Marker, eventCondition: ["Operate:Add", "Id:regex:^(0[123467])$"],
        userControl: Debugging)]
    public void P5A1_一运_记录头标(Event ev, ScriptAccessory sa)
    {
        // 只取攻击1234与锁链12
        if (_top.当前阶段 != 5.1) return;

        lock (_pd)
        {
            var mark = ev.Id0();
            var tidx = sa.GetPlayerIdIndex((uint)ev.TargetId);
            var targetJob = sa.GetPlayerJobByIndex(tidx);
            sa.DebugMsg($"检测到{targetJob} 被标 ev.Id {mark}");
            _pd.AddActionCount();
            var pdVal = mark switch
            {
                1 => 10,    // 攻击1
                2 => 20,    // 攻击2
                3 => 30,    // 攻击3
                4 => 40,    // 攻击4
                6 => 100,   // 锁链1
                7 => 200,   // 锁链2
                _ => 0
            };
            _pd.AddPriority(tidx, pdVal);
            if (_pd.ActionCount != 6) return;
            sa.DebugMsg($"P5_一运_记录头标：头标记录完毕");
            sa.DebugMsg($"{_pd.ShowPriorities()}");
            _top.P5A.头标记录 = true;   // 头标记录
        }
    }

    [ScriptMethod(name: "P5A1_一运_定位光头", eventType: EventTypeEnum.PlayActionTimeline, eventCondition: ["SourceDataId:14669", "Id:7747"],
        userControl: Debugging)]
    public void P5A1_一运_定位光头(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.1) return;
        var spos = ev.SourcePosition;
        var dir = spos.GetRadian(Center).RadianToRegion(4, isDiagDiv: true);
        _top.P5A.光头位置 = dir;
        _top.P5A.蟑螂位置 = (dir + 2) % 4;
        sa.DebugMsg($"一运光头位置：{_top.P5A.光头位置}，一运蟑螂位置：{_top.P5A.蟑螂位置}");
        _top.P5A.光头蟑螂定位 = true;
    } 

    [ScriptMethod(name: "P5A1_一运_初始位置指路", eventType: EventTypeEnum.PlayActionTimeline, eventCondition: ["SourceDataId:14669", "Id:7747"],
        userControl: true)]
    public async void P5A1_一运_初始位置指路(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.1) return;
        var runId = _runId;

        await WaitUntilConditions([() => _top.P5A.远线搭档记录], timeoutMs: 5000);
        if (runId != _runId || _top.当前阶段 != 5.1) return;
        await WaitUntilConditions([() => _top.P5A.头标记录]);
        if (runId != _runId || _top.当前阶段 != 5.1) return;
        await WaitUntilConditions([() => _top.P5A.光头蟑螂定位]);
        if (runId != _runId || _top.当前阶段 != 5.1) return;

        var myIndex = sa.GetMyIndex();
        var myPdVal = _pd[myIndex];

        // 远线无标玩家自动匹配搭档，并修正优先级
        if (IsFarLineWithoutMarker(myPdVal))
        {
            int partnerIndex = FindFarLinePartnerIndex(myPdVal);
            int partnerChain = _pd[partnerIndex].GetDecimalDigit(2); // 1 or 2
            _pd.AddPriority(myIndex, partnerChain * 100 + 10);  // 11 or 21
            sa.DebugMsg($"远线无标玩家找到搭档：{sa.GetPlayerJobByIndex(partnerIndex)}");
        }

        // 2. 统一优先级 markerVal
        for (int i = 0; i < 8; i++)
            _pd[i] = (_pd[i] % 1000) / 10;

        int markerVal = _pd[myIndex];
        sa.DebugMsg($"经矫正，markerVal = {markerVal}");

        // 3. 计算待命点
        Vector3 wait1 = CalcWaitPoint(markerVal, isLeft: true );
        Vector3 wait2 = CalcWaitPoint(markerVal, isLeft: false);

        // 4. 画指引
        sa.DrawGuidance(wait1, 0, 5000, "P5A1_一运_待命地点1", sa.Data.DefaultSafeColor);
        sa.DrawGuidance(wait2, 0, 5000, "P5A1_一运_待命地点2", sa.Data.DefaultSafeColor);

        // 5. 重置信号量
        _top.P5A.远线搭档记录 = false;
        _top.P5A.头标记录 = false;
        _top.P5A.光头蟑螂定位 = false;

        return;

        bool IsFarLineWithoutMarker(int pd) => pd >= 1000 && pd.GetDecimalDigit(2) == 0;

        int FindFarLinePartnerIndex(int myPd)
        {
            // 千位 1 -> 找降序第3（index 2）；千位 2 -> 找降序第1（index 0）
            int thousand = myPd / 1000;
            return _pd.GetEntryAtRank(thousand == 2 ? 0 : 2, true).Key;
        }

        Vector3 CalcWaitPoint(int marker, bool isLeft)
        {
            Vector3 raw = isLeft ? new Vector3(90f, 0, 106f) : new Vector3(110f, 0, 106f);

            bool needBack  = marker is 3 or 4 or 20 or 21;      // 靠外组
            bool useOmega  = marker is 10 or 11 or 20 or 21;    // 远线组
            int  dir       = useOmega ? _top.P5A.光头位置 : _top.P5A.蟑螂位置;

            if (needBack) raw += new Vector3(0, 0, 8);
            return raw.RotateAndExtend(Center, 90f.DegToRad() * dir);
        }
    }

    [ScriptMethod(name: "P5A1_一运_记录拳头", eventType: EventTypeEnum.AddCombatant, eventCondition: ["DataId:regex:^(157(09|10))$"], userControl: Debugging)]
    public void P5A1_一运_记录拳头(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.1) return;

        const uint BLUE_ROCKET  = 15709;
        // const uint YELLOW_ROCKET = 15710;

        var myPos = sa.Data.MyObject.Position;

        // 1. 计算玩家四分之一半场
        if (_top.P5A.玩家四分之一半场 < 0)
            _top.P5A.玩家四分之一半场 = myPos.GetRadian(Center).RadianToRegion(4, isDiagDiv: false);

        // 2. 判断拳头四分之一半场
        int mobRegion = ev.SourcePosition.GetRadian(Center).RadianToRegion(4, isDiagDiv: false);
        if (mobRegion != _top.P5A.玩家四分之一半场) return;

        // 3. 统计
        lock (_pd)
        {
            _pd.AddActionCount();
            _top.P5A.拳头数量++;
            _top.P5A.拳头颜色 += ev.DataId() == BLUE_ROCKET ? 1 : -1;

            sa.DebugMsg($"玩家半场刷出第{_top.P5A.拳头数量}个拳头，" + $"颜色{(ev.DataId() == BLUE_ROCKET ? "蓝" : "黄")}，" + $"颜色累计值={_top.P5A.拳头颜色}");
        }

        // 4. 14 只怪（6 头标 + 8 拳头）全部刷完
        if (_pd.ActionCount != 14) return;
        _top.P5A.拳头记录 = true;
        sa.Method.RemoveDraw($"P5A1_一运_待命地点.*");
    }

    [ScriptMethod(name: "P5A1_一运_拳头待命指路", eventType: EventTypeEnum.AddCombatant, eventCondition: ["DataId:regex:^(157(09|10))$"],
        userControl: true, suppress: 10000)]
    public async void P5A1_一运_拳头待命指路(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.1) return;
        var runId = _runId;
        await WaitUntilConditions([() => _top.P5A.拳头记录]);
        if (runId != _runId || _top.当前阶段 != 5.1) return;
        try
        {
            var myIndex = sa.GetMyIndex();
            var markerVal = _pd[myIndex];

            var isOutside = markerVal is 3 or 4 or 20 or 21;    // 攻3，攻4，锁2，禁2
            var isRemoteTetherOutside = markerVal is 20 or 21;  // 锁2，禁2

            // var myQuadrant = _top.P5A.玩家四分之一半场;
            var punchCountAtMyQuadrant = _top.P5A.拳头数量;
            var punchColorAtMyQuadrant = _top.P5A.拳头颜色;

            // 1. 内场玩家，不交换，直接站象限点
            if (!isOutside)
            {
                // isRemoteTetherOutside 决定玩家是靠近远线组（欧米茄）还是靠近近线组（蟑螂）
                Vector3 pos = GetQuadrantPoint(isRemoteTetherOutside, _top.P5A.光头位置, _top.P5A.玩家四分之一半场);
                sa.DrawGuidance(pos, 0, 5000, $"P5A1_一运_拳头", sa.Data.DefaultSafeColor);
                return;
            }

            // 2. 拳头数量不对，不绘图
            if (punchCountAtMyQuadrant != 2)
            {
                // 缺人，不给具体坐标
                sa.Method.TextInfo("观察同组拳头颜色是否交换", 4000, true);
                return;
            }

            // 3. 检测拳头是否同色，镜像换点
            bool needSwap = punchColorAtMyQuadrant != 0;
            Vector3 final = GetQuadrantPoint(isRemoteTetherOutside, _top.P5A.光头位置, _top.P5A.玩家四分之一半场);
            if (needSwap)
                final = MirrorAcrossBoss(final, _top.P5A.光头位置);
            sa.DrawGuidance(final, 0, 5000, $"P5A1_一运_拳头", sa.Data.DefaultSafeColor);
        }
        finally
        {
            _top.P5A.拳头记录 = false;
        }
        return;

        Vector3 GetQuadrantPoint(bool isRemoteTetherOutside, int omegaDir, int myQuadrant)
        {
            // 所有坐标以第0象限（右下）为原型，后面统一做象限镜像
            Vector3 raw = isRemoteTetherOutside ? new Vector3(102.7f, 0, 110f) : new Vector3(108.7f, 0, 110f);

            // Boss 在奇数方向时整体顺时针旋转 -90°
            if (omegaDir % 2 == 1)
                raw = raw.RotateAndExtend(new Vector3(109.9f, 0, 110f), -90f.DegToRad());

            raw = myQuadrant switch
            {
                1 => raw.FoldPointVertical(Center.Z),
                2 => raw.PointCenterSymmetry(Center),
                3 => raw.FoldPointHorizon(Center.X),
                _ => raw,
            };

            return raw;
        }

        Vector3 MirrorAcrossBoss(Vector3 pos, int omegaDir)
        {
            return omegaDir % 2 == 0
                ? pos.FoldPointHorizon(Center.X)
                : pos.FoldPointVertical(Center.Z);
        }
    }

    [ScriptMethod(name: "P5A1_一运_激光手旋转引导位置", eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:regex:^(009[CD])$"], userControl: true)]
    public void P5A1_一运_激光手旋转引导位置(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.1) return;
        const int ICON_ROTATE_CW  = 156;   // 009C

        lock (_top.P5A.激光手方向字典)
        {
            bool    isCw    = ev.Id0() == ICON_ROTATE_CW;
            ulong   tid     = ev.TargetId;
            Vector3 tpos    = sa.GetById(tid)?.Position ?? Center;
            Vector3 baitPos = tpos.RotateAndExtend(Center, (isCw ? 5f : -5f).DegToRad(), -1f);
            int     region  = tpos.GetRadian(Center).RadianToRegion(12, isDiagDiv: true);

            sa.DebugMsg($"激光手方向字典中添加：Key: {region} / 12, Value: {baitPos}");
            _top.P5A.激光手方向字典.TryAdd(region, baitPos);

            var dp = sa.DrawCircle(baitPos, 0, 10000, $"P5A1_一运_激光手旋转引导位置", 0.5f, sa.Data.DefaultSafeColor, draw: false);
            dp.Color = sa.Data.DefaultSafeColor.WithW(3f);
            sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Circle, dp);
        }
    }

    [ScriptMethod(name: "P5A1_一运_玩家引导激光手指路", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31587"], userControl: true)]
    public void P5A1_一运_玩家引导激光手指路(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.1) return;
        if (ev.TargetId != sa.Data.Me) return;

        // 这一条判断会因为suppress被return回去，所以suppress的使用场景需注意，事件确认可被触发。否则就用bool。
        if (_top.P5A.第一根远线拉断) return;
        _top.P5A.第一根远线拉断 = true;
        _top.P5A.开启玩家引导激光手指路 = true;

        // 1. 基础数据
        int     myIndex = sa.GetMyIndex();
        int     marker  = _pd[myIndex];
        Vector3 myPos   = ev.TargetPosition;

        bool isShieldTarget = marker is 10 or 11;               // 锁1 禁1，需往场中被盾击
        bool isOutside      = marker is 3 or 4 or 20 or 21;     // 攻3，攻4，锁2，禁2，偏场外
        bool isBind         = marker is 10 or 20 or 11 or 21;   // 锁1，锁2，禁1，禁2

        // 2. 计算光头12方向与手臂编号
        int     omega12  = _top.P5A.光头位置 * 3;          // 0~11
        int     armUnit  = CalcArmUnit(omega12, isOutside, isBind, myPos, Center);
        _top.P5A.玩家引导激光手方位 = armUnit;

        Vector3 guidePos = isShieldTarget
            ? new Vector3(100, 0, 105).RotateAndExtend(Center, armUnit * 30f.DegToRad())
            : _top.P5A.激光手方向字典[armUnit];

        sa.DrawGuidance(guidePos, 0, 4000, isShieldTarget ? "P5A1_一运_玩家引导激光手指路_场中" : "P5A1_一运_玩家引导激光手指路_拳头", sa.Data.DefaultDangerColor);
        return;

        int CalcArmUnit(int omega12, bool outside, bool bind, Vector3 myPos, Vector3 center)
        {
            Vector3 omegaPos = new Vector3(100, 0, 120).RotateAndExtend(center, omega12 * 30f.DegToRad());
            bool isRight = IsAtRight(omegaPos, myPos, center);
            // 3-bit 编码
            int code = (outside ? 4 : 0) | (isRight ? 2 : 0) | (bind ? 1 : 0);

            return code switch
            {
                0b111 => (omega12 + 1)  % 12,
                0b110 => (omega12 + 5)  % 12,
                0b101 => (omega12 + 11) % 12,
                0b100 => (omega12 + 7)  % 12,
                0b010 => (omega12 + 3)  % 12,
                0b000 => (omega12 + 9)  % 12,

                0b011 => (omega12 + 3)  % 12,
                0b001 => (omega12 + 9)  % 12,
                _     => -1
            };
        }

        bool IsAtRight(Vector3 posReference, Vector3 posTarget, Vector3 posCenter) =>
            posTarget.GetRadian(posCenter).GetDiffRad(posReference.GetRadian(posCenter)) > 0;
    }

    [ScriptMethod(name: "P5A1_一运_玩家引导激光手指路刷新", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31482"],
        userControl: Debugging, suppress: 10000)]
    public void P5A1_一运_玩家引导激光手指路刷新(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.1) return;
        sa.Method.RemoveDraw($"P5A1_一运_玩家引导激光手指路.*");

        if (!_top.P5A.开启玩家引导激光手指路) return;

        var myIndex = sa.GetMyIndex();
        var markerVal = _pd[myIndex];
        var isShieldTarget = markerVal is 10 or 11; 
        if (isShieldTarget) return;

        sa.DebugMsg($"玩家引导激光手方位为：{_top.P5A.玩家引导激光手方位} / 12");
        Vector3 armUnitPos = _top.P5A.激光手方向字典[_top.P5A.玩家引导激光手方位];

        sa.DrawGuidance(armUnitPos, 0, 4000, $"P5A1_一运_引导拳头", sa.Data.DefaultSafeColor);
    }

    [ScriptMethod(name: "P5A1_一运_转转手引导指路删除", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31600"],
        userControl: Debugging, suppress: 10000)]
    public void P5A1_一运_转转手引导指路删除(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.1) return;
        sa.Method.RemoveDraw($"P5A1_一运_引导拳头");
    }

    [ScriptMethod(name: "P5A1_一运_玩家场中盾引导指路", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31482"],
        userControl: true, suppress: 10000)]
    public void P5A1_一运_玩家场中盾引导指路(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.1) return;
        var myIndex = sa.GetMyIndex();
        var markerVal = _pd[myIndex];

        if (markerVal is not 10 and not 11) return;
        var myArmUnit = _top.P5A.玩家引导激光手方位;

        var centerBiasPos = new Vector3(100, 0, 105).RotateAndExtend(Center, myArmUnit * 30f.DegToRad());
        sa.DrawGuidance(centerBiasPos, 0, 3000, $"P5A1_一运_场中盾连击引导", sa.Data.DefaultSafeColor);
    }

    [ScriptMethod(name: "P5A1_一运_转转手引导后近线待命指路", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31600"],
        userControl: true, suppress: 10000)]
    public void P5A1_一运_转转手引导后近线待命指路(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.1) return;
        var myIndex = sa.GetMyIndex();
        var markerVal = _pd[myIndex];

        if (markerVal is not 1 and not 2 and not 3 and not 4) return;
        var myArmUnit = _top.P5A.玩家引导激光手方位;

        var standByPos = new Vector3(100, 0, 114).
            RotateAndExtend(Center, MathF.Round((float)myArmUnit * 2 / 3) * 45f.DegToRad());
        sa.DrawGuidance(standByPos, 0, 6000, $"P5A1_一运_转转手引导后近线待命指路", sa.Data.DefaultSafeColor);
    }

    [ScriptMethod(name: "P5A1_一运_光头左右扫描记录", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(3163[89])$"],
        userControl: Debugging)]
    public void P5A1_一运_光头左右扫描记录(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.1) return;
        const uint OMEGA_RIGHT_CANNON = 31638;
        _top.P5A.光头左右扫描 = ev.ActionId == OMEGA_RIGHT_CANNON ? 1 : 2;
    }

    [ScriptMethod(name: "P5A1_一运_玩家小电视Buff记录", eventType: EventTypeEnum.StatusAdd, eventCondition: ["StatusID:regex:^(345[23])$"],
        userControl: Debugging)]
    public void P5A1_一运_玩家小电视Buff记录(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.1) return;
        var tidx = sa.GetPlayerIdIndex((uint)ev.TargetId);
        _pd.AddPriority(tidx, 100);    // 小电视点名+100
        const uint PLAYER_RIGHT_CANNON = 3452;
        _top.P5A.玩家左右扫描 = ev.StatusId == PLAYER_RIGHT_CANNON ? 1 : 2; // 右刀1，左刀2
    }

    [ScriptMethod(name: "P5A1_一运_盾连击目标记录", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31528", "TargetIndex:1"],
        userControl: Debugging)]
    public void P5A1_一运_盾连击目标记录(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.1) return;
        sa.Method.RemoveDraw($"P5A1_一运_场中盾连击引导");
        var tidx = sa.GetPlayerIdIndex((uint)ev.TargetId);
        _pd.AddPriority(tidx, 1000);    // 盾连击目标+1000
        _top.P5A.盾连击记录 = true;
    }

    [ScriptMethod(name: "P5A1_一运_分摊与小电视指路", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31528"],
        userControl: true)]
    public async void P5A1_一运_分摊与小电视指路(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.1) return;
        var runId = _runId;
        await WaitUntilConditions([() => _top.P5A.盾连击记录], timeoutMs: 1000);
        if (runId != _runId || _top.当前阶段 != 5.1) return;

        try
        {
            int myIndex   = sa.GetMyIndex();
            int myPriVal  = _pd[myIndex];
            int markerVal = myPriVal % 100;          // 仅头标

            // 1. 近线组直接退出
            if (markerVal is 1 or 2 or 3 or 4) return;

            // 2. 是否同目标，小电视点名+100、盾连击+1000
            bool isSameTarget = _pd.GetEntryAtRank(0, true).Value >= 1100;

            // 3. 计算原始坐标（以光头在C、右刀为基准）
            Vector3 shieldPos = new(99f + (isSameTarget ? -3.5f : 0), 0, 115f);
            Vector3 stackPos  = new(99f + (isSameTarget ? 0 : -3.5f), 0, 100f);
            sa.DebugMsg($"分摊位置：{stackPos}，盾连击位置：{shieldPos}");

            // 4. 左右刀镜像
            if (_top.P5A.光头左右扫描 == 2)   // 1 右 2 左
            {
                shieldPos = shieldPos.FoldPointHorizon(Center.X);
                stackPos  = stackPos.FoldPointHorizon(Center.X);
            }

            // 5. 旋转到光头当前方向
            float rotRad = _top.P5A.光头位置 * 90f.DegToRad();
            shieldPos = shieldPos.RotateAndExtend(Center, rotRad);
            stackPos  = stackPos.RotateAndExtend(Center, rotRad);

            // 6. 画指引
            bool isShield = myPriVal / 1000 == 1;
            sa.DrawGuidance(isShield ? shieldPos : stackPos, 0, 5000, isShield ? "P5A1_一运_盾连击指路" : "P5A1_一运_分摊指路", sa.Data.DefaultSafeColor);

            // 7. 画小电视面向辅助
            bool isTv = myPriVal % 1000 >= 100;
            if (isTv)
            {
                int faceDir = (_top.P5A.光头位置 + (_top.P5A.光头左右扫描 != _top.P5A.玩家左右扫描 ? 2 : 0)) % 4;
                DrawFacingArrow(sa, faceDir, true,  "P5A1_一运_小电视面向辅助_正确面向");
                DrawFacingArrow(sa, faceDir, false, "P5A1_一运_小电视面向辅助_自身");
                sa.Method.TextInfo("小电视，站在外侧", 3000, true);
            }
            else
            {
                sa.Method.TextInfo("躲避小电视，站在内侧", 3000, true);
            }

        }
        finally
        {
            _top.P5A.盾连击记录 = false;
        }
        return;

        void DrawFacingArrow(ScriptAccessory sa, int dir, bool isSupport, string name)
        {
            var dp = sa.DrawLine(sa.Data.Me, 0, 0, 5000, name,
                isSupport ? dir * 90f.DegToRad() : 0, 1f, 4.5f,
                (isSupport) ? sa.Data.DefaultSafeColor : sa.Data.DefaultDangerColor, draw: false);
            dp.FixRotation = isSupport;
            sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Arrow, dp);
        }
    }

    [ScriptMethod(name: "*P5A1_一运_小电视自动面向辅助", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(3163[89])$"], userControl: true)]
    public void P5A1_一运_小电视自动面向辅助(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.1) return;
        if (!SpecialMode) return;

        // 1. 判断进入条件
        int  myIndex  = sa.GetMyIndex();
        int  myPriVal = _pd[myIndex];
        bool isTv     = myPriVal % 1000 >= 100;
        if (!isTv) return;

        var myObject = sa.Data.MyObject;
        if (myObject == null) return;

        // 2. 设置正确面向
        int correctFaceDir = (_top.P5A.光头位置 + (_top.P5A.光头左右扫描 != _top.P5A.玩家左右扫描 ? 2 : 0)) % 4;
        float correctFaceRotation = correctFaceDir * 90f.DegToRad();

        // 3. 开启触发
        _top.P5A.小电视面向辅助Framework = sa.Method.RegistFrameworkUpdateAction(Action);
        return;

        void Action()
        {
            var myRotation = myObject.Rotation;
            var rotationDiff = MathF.Abs(myRotation.GetDiffRad(correctFaceRotation));
            if (!sa.IsMoving() && rotationDiff > 0.1f && (DateTime.Now - _top.P5A.小电视面向辅助触发时间).TotalMilliseconds > 250)
            {
                _top.P5A.小电视面向辅助触发时间 = DateTime.Now;
                sa.SetRotation(myObject, correctFaceRotation);
            }
        }
    }

    [ScriptMethod(name: "P5A1_一运_小电视自动面向辅助关闭", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3163[89])$"], userControl: Debugging)]
    public void P5A1_一运_小电视自动面向辅助关闭(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.1) return;
        sa.Method.UnregistFrameworkUpdateAction(_top.P5A.小电视面向辅助Framework);
    }

    [ScriptMethod(name: "P5A1_一运_绘图删除准备一传", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(31529)$"],
        userControl: Debugging)]
    public void P5A1_一运_绘图删除准备一传(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.1) return;
        _top.当前阶段 = 5.15;
        sa.Method.RemoveDraw("P5A1_一运.*");

        for (int i = 0; i < 8; i++)
        {
            _pd[i] %= 100;    // 保留个位与十位，即删除小电视与盾连击记录
        }
        sa.DebugMsg($"一传：经矫正，{_pd.ShowPriorities()}");
    }

    [ScriptMethod(name: "———————— 《P5A2 一传》 ————————", eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P5A2_一传_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P5A2_一传_蟑螂左右刀记录", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(3163[67])$"],
        userControl: Debugging)]
    public void P5A2_一传_蟑螂左右刀记录(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.15) return;
        const uint BEETLE_RIGHT_CLEAVE = 31636;
        _top.P5A.蟑螂左右刀 = ev.ActionId == BEETLE_RIGHT_CLEAVE ? 1 : 2;
        _top.P5A.蟑螂左右刀记录 = true;
    }

    [ScriptMethod(name: "P5A2_一传_蟑螂左右刀", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(3163[67])$"],
        userControl: true)]
    public void P5A2_一传_蟑螂左右刀(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.15) return;
        const uint BEETLE_RIGHT_CLEAVE = 31636;
        var rot = ev.ActionId == BEETLE_RIGHT_CLEAVE ? -float.Pi / 2 : float.Pi / 2;
        sa.DrawFan(ev.SourceId, 0, 10000, $"P5A2_一传_蟑螂左右刀", 210f.DegToRad(), rot, 90, 0, sa.Data.DefaultDangerColor);
    }

    [ScriptMethod(name: "P5A2_一传_指路", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(3163[67])$"],
    userControl: true)]
    public async void P5A25_一传_指路(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.15) return;
        if (!await WaitUntilConditions([() => _top.P5A.蟑螂左右刀记录], timeoutMs: 10000)) return;
        if (_top.当前阶段 != 5.15) return;
        try
        {
            int myIndex = sa.GetMyIndex();
            int marker  = _pd[myIndex];

            // 1. 配置表：marker -> 坐标（以蟑螂右刀、蟑螂在C为基准）
            // 后续只改这里即可
            Vector3[] basePos =
            {
                new(98f,   0, 119f),    // 1   Atk1   FarTarget
                new(89.4f, 0, 83.8f),   // 2   Atk2   FarTarget
                new(91.1f, 0, 111.1f),  // 3   Atk3   NearTarget
                new(86.3f, 0, 113.7f),  // 4   Atk4   NearTarget
                new(80.5f, 0, 100f),    // 10  Bind1  FarSource
                new(93.5f, 0, 100f),    // 20  Bind2  NearSource
                new(83.8f, 0, 89f),     // 11  Stop1  Idle
                new(83.8f, 0, 89f)      // 21  Stop2  Idle
            };

            // 2. 自动映射：marker到索引
            List<int> map = [1, 2, 3, 4, 10, 20, 11, 21]; // 与 basePos 下标一一对应
            int idx = map.IndexOf(marker);
            if (idx < 0)
            {
                sa.DebugMsg($"玩家标点信息{marker}读取错误");
                return;
            }

            Vector3 pos = basePos[idx];

            const int BEETLE_RIGHT_CLEAVE_RECORD = 1;
            // 3. 左右刀镜像
            if (_top.P5A.蟑螂左右刀 != BEETLE_RIGHT_CLEAVE_RECORD)          // 1 右 2 左
                pos = pos.FoldPointHorizon(Center.X);

            // 4. 方位旋转
            pos = pos.RotateAndExtend(Center, _top.P5A.蟑螂位置 * 90f.DegToRad());
            sa.DrawGuidance(pos, 0, 5000, "P5A2_一传_指路", sa.Data.DefaultSafeColor);
        }
        finally
        {
            _top.P5A.蟑螂左右刀记录 = false;
        }
    }

    [ScriptMethod(name: "P5A2_一传_指路移除", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3163[67])$"],
        userControl: Debugging)]
    public void P5A2_一传_指路移除(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 5.15) return;
        sa.Method.RemoveDraw("P5A2_一传.*");
    }

    #endregion P5A 一运一传

    private class P5AStateParams
    {
        public int 蟑螂位置 = 0;
        public int 光头位置 = 0;
        public int 玩家四分之一半场 = -1;
        public int 拳头数量 = 0;
        public int 拳头颜色 = 0;
        public int 玩家引导激光手方位 = 0;
        public int 光头左右扫描 = 0;
        public int 玩家左右扫描 = 0;
        public int 蟑螂左右刀 = 0;

        public Dictionary<int, Vector3> 激光手方向字典 = new();

        public bool 开启玩家引导激光手指路 = false;
        public bool 第一根远线拉断 = false;

        public volatile bool 远线搭档记录;
        public volatile bool 头标记录;
        public volatile bool 光头蟑螂定位;
        public volatile bool 拳头记录;
        public volatile bool 盾连击记录;
        public volatile bool 蟑螂左右刀记录;

        public string 小电视面向辅助Framework = "";
        public DateTime 小电视面向辅助触发时间 = DateTime.MinValue;

        // 一键重置方法
        public void Reset(ScriptAccessory sa)
        {
            蟑螂位置 = 0;
            光头位置 = 0;
            玩家四分之一半场 = -1;
            拳头数量 = 0;
            拳头颜色 = 0;
            玩家引导激光手方位 = 0;
            光头左右扫描 = 0;
            玩家左右扫描 = 0;
            蟑螂左右刀 = 0;

            开启玩家引导激光手指路 = false;
            第一根远线拉断 = false;

            激光手方向字典 = new Dictionary<int, Vector3>();
            小电视面向辅助触发时间 = DateTime.MinValue;

            sa.Method.UnregistFrameworkUpdateAction(小电视面向辅助Framework);
            小电视面向辅助Framework = "";
        }

    }
}
