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
        public readonly P6StateParams P6 = new();
    }

    #region P6 宇宙记忆

    [ScriptMethod(name: "———————— 《P6 宇宙记忆》 ————————", eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P6_普通攻击_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "*P6_欧米茄_透明化", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31649"], 
        userControl: true)]
    public void P6_欧米茄_透明化(Event ev, ScriptAccessory sa)
    {
        if (!SpecialMode) return;
        if (sa.GetById(ev.SourceId) is not { } obj) return;
        if (obj.DataId != 15725) return;
        sa.AlphaModify(obj, 0.3f);
    }
    
    [ScriptMethod(name: "P6_宇宙记忆_分P", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31649"],
        userControl: Debugging)]
    public void P6_宇宙记忆_分P(Event ev, ScriptAccessory sa)
    {
        _top.当前阶段 = 6;
        _top.P6.Reset(sa);
        _top.P6.BossId = ev.SourceId;
        ResetSupportUnitVisibility(sa);
        sa.DebugMsg($"当前阶段为：{_top.当前阶段}");
    }

    [ScriptMethod(name: "P6_普通攻击绘图", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31649", "TargetIndex:1"],
        userControl: true)]
    public void P6_普通攻击绘图(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 != 6) return;
        _top.P6.启用普攻提示 = true;
        P6_显示普攻范围(sa);
    }

    private void P6_显示普攻范围(ScriptAccessory sa)
    {
        if (!_top.P6.启用普攻提示) return;
        var runId = _runId;
        var bossId = _top.P6.BossId;
        var myIndex = sa.GetMyIndex();
        var safe = sa.Data.DefaultSafeColor.WithW(2f);
        var danger = sa.Data.DefaultDangerColor.WithW(2f);
        var needRetreat = false;
        var needEnmity = false;
        sa.DrawCircle(sa.Data.Me, 0, int.MaxValue, "P6_普通攻击绘图_最远", 5f, Vector4.Zero, update: dp =>
        {
            dp.Color = Vector4.Zero;
            if (runId != _runId || _top.当前阶段 < 6) return;
            var farthest = -1;
            var maxDistance = -1f;
            var party = sa.Data.PartyList;
            for (var i = 0; i < party.Count; i++)
            {
                if (sa.GetById(party[i]) is not { } member) continue;
                var distance = Vector3.DistanceSquared(member.Position, Center);
                if (distance < maxDistance) continue;
                maxDistance = distance;
                farthest = i;
            }
            if (farthest < 0) return;
            dp.Owner = party[farthest];
            dp.Color = myIndex == 1 && farthest == 1 ? safe : danger;
            if (myIndex != 1) return;
            if (farthest != 1 && !needRetreat) sa.Method.TextInfo("退到最远！", 1500, true);
            needRetreat = farthest != 1;
        });
        if (myIndex == 1)
            sa.DrawArrow(sa.Data.Me, Center, 0, int.MaxValue, "P6_普通攻击绘图_远离指示线", 180f.DegToRad(),
                1f, 1f, Vector4.Zero, byY: true, update: dp =>
                    dp.Color = runId == _runId && needRetreat ? sa.Data.DefaultSafeColor : Vector4.Zero);

        sa.DrawCircle(sa.Data.Me, 0, int.MaxValue, "P6_普通攻击绘图_一仇", 5f, Vector4.Zero, update: dp =>
        {
            dp.Color = Vector4.Zero;
            if (runId != _runId || _top.当前阶段 < 6) return;
            if (!sa.Data.EnmityList.TryGetValue(bossId, out var list) || !list.Any()) return;
            var index = sa.GetPlayerIdIndex((uint)list[0]);
            if (index < 0) return;
            dp.Owner = sa.Data.PartyList[index];
            dp.Color = myIndex == 0 && index == 0 ? safe : danger;
            if (myIndex != 0) return;
            if (index != 0 && !needEnmity) sa.Method.TextInfo("建立一仇！", 1500, true);
            needEnmity = index != 0;
        });
    }

    [ScriptMethod(name: "P6_宇宙龙炎_绘图", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31654"],
        userControl: true)]
    public async void P6_宇宙龙炎_绘图(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        if (!await WaitUntilConditions([() => _top.P6.宇宙龙炎绘图开启], timeoutMs: 20000)) return;

        var sid = ev.SourceId;
        var myIndex = sa.GetMyIndex();
        var isTank = myIndex <= 1;
        var dp1 = sa.DrawDonut(sid, 0, 10000, $"P6_宇宙龙炎_绘图1", 8f, 7.7f, (isTank) ? sa.Data.DefaultSafeColor : sa.Data.DefaultDangerColor, draw: false);
        dp1.Color = isTank ? sa.Data.DefaultSafeColor.WithW(5f) : sa.Data.DefaultDangerColor.WithW(5f);
        dp1.SetDistanceOrder(true, true, 1);
        var dp2 = sa.DrawDonut(sid, 0, 10000, $"P6_宇宙龙炎_绘图2", 8f, 7.7f, (isTank) ? sa.Data.DefaultSafeColor : sa.Data.DefaultDangerColor, draw: false);
        dp2.Color = isTank ? sa.Data.DefaultSafeColor.WithW(5f) : sa.Data.DefaultDangerColor.WithW(5f);
        dp2.SetDistanceOrder(true, true, 2);
        var dp3 = sa.DrawDonut(sid, 0, 10000, $"P6_宇宙龙炎_绘图3", 6f, 5.7f, (!isTank) ? sa.Data.DefaultSafeColor : sa.Data.DefaultDangerColor, draw: false);
        dp3.Color = !isTank ? sa.Data.DefaultSafeColor.WithW(5f) : sa.Data.DefaultDangerColor.WithW(5f);
        dp3.SetDistanceOrder(true, true, 3);
        sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Donut, dp1);
        sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Donut, dp2);
        sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Donut, dp3);
    }

    [ScriptMethod(name: "P6_宇宙龙炎_绘图删除", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31655"],
        userControl: Debugging, suppress: 500)]
    public void P6A_宇宙龙炎_绘图删除(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        sa.Method.RemoveDraw($"P6.*");

        switch (_top.当前阶段)
        {
            case 6.1:
                _top.P6.ResetCosmoArrow(sa);
                break;
            case 6.2:
                _top.P6.ResetUnlimitedWaveCannon();
                _top.P6.ResetSpreadWaveCannon();
                break;
        }

        P6_显示普攻范围(sa);
        _top.P6.宇宙龙炎绘图开启 = false;
    }

    [ScriptMethod(name: "P6_波动炮_分摊位置绘图", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31657"],
        userControl: true)]
    public async void P6_波动炮_分摊位置绘图(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        if (!await WaitUntilConditions([() => _top.P6.波动炮分摊绘图开启], timeoutMs: 20000)) return;
        var isTank = sa.GetMyIndex() <= 1;
        var stackPos = new Vector3(100, 0, isTank ? 103 : 109);
        sa.DrawGuidance(stackPos, 0, 10000, $"P6_波动炮_分摊位置绘图", sa.Data.DefaultSafeColor);
    }

    [ScriptMethod(name: "P6_波动炮_八方攻击计数", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31659"],
        userControl: Debugging, suppress: 500)]
    public void P6_波动炮_八方攻击计数(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        _top.P6.波动炮判定次数++;
        if (_top.P6.波动炮判定次数 < 2) return;
        sa.Method.RemoveDraw($"P6_波动炮_八方指路.*");
        sa.Method.RemoveDraw($"P6_波动炮_指引线.*");
        _top.P6.波动炮分摊绘图开启 = true;
    }

    [ScriptMethod(name: "P6_波动炮_分摊绘图删除", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31658"],
        userControl: Debugging, suppress: 500)]
    public void P6_波动炮_分摊绘图删除(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        sa.Method.RemoveDraw($".*");
        switch (_top.当前阶段)
        {
            case 6.1:
                _top.P6.ResetUnlimitedWaveCannon();
                _top.P6.ResetSpreadWaveCannon();
                break;
            case 6.2:
                _top.P6.ResetCosmoArrow(sa);
                break;
        }
        P6_显示普攻范围(sa);
        _top.P6.波动炮八方绘图开启 = false;
        _top.P6.波动炮分摊绘图开启 = false;
    }

    #endregion 宇宙记忆

    #region P6A 宇宙天箭

    [ScriptMethod(name: "———————— 《P6A 宇宙天箭》 ————————", eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P6A_宇宙天箭_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P6A_宇宙天箭_分P", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31650"],
        userControl: Debugging)]
    public void P6A_宇宙天箭_分P(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        _top.当前阶段 = _top.当前阶段 == 6.1 ? 6.2 : 6.1;
        sa.DebugMsg($"当前阶段为：{_top.当前阶段} 宇宙天箭");
        _top.P6.ResetAutoAttack(sa, false);
        _top.P6.宇宙天箭读条开始 = true;
    }

    [ScriptMethod(name: "P6A_宇宙天箭_类型判断", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31651"],
        userControl: Debugging, suppress: 1000)]
    public async void P6A_宇宙天箭_类型判断(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;

        if (!await WaitUntilConditions([() => _top.P6.宇宙天箭读条开始])) return;
        if (_top.P6.宇宙天箭类型判断完毕) return;

        var region = ev.SourcePosition.GetRadian(Center).RadianToRegion(8, isDiagDiv: true);
        _top.P6.宇宙天箭是内天箭 = region % 2 == 0;
        _top.P6.宇宙天箭类型判断完毕 = true;
        sa.DebugMsg($"P6A_宇宙天箭_类型判断：阶段 {_top.当前阶段} 的宇宙天箭，类型为 {(_top.P6.宇宙天箭是内天箭 ? "内" : "外")} 天箭");
    }

    [ScriptMethod(name: "P6A_宇宙天箭_读条完毕", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31650"],
        userControl: Debugging)]
    public void P6A_宇宙天箭_读条完毕(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        _top.P6.宇宙天箭读条开始 = false;
    }

    [ScriptMethod(name: "*P6A_宇宙天箭_屏蔽特效", eventType: EventTypeEnum.ActionEffect,
        eventCondition: ["ActionId:regex:^(3165[12])$", "TargetIndex:1"], userControl: true)]
    public void P6A_宇宙天箭_屏蔽特效(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        if (!SpecialMode) return;
        if (_top.P6.宇宙天箭判定次数 > 4) return;
        sa.WriteVisible(sa.GetById(ev.SourceId), false);
    }

    [ScriptMethod(name: "P6A_宇宙天箭_判定次数增加", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(3165[12])$"],
        userControl: Debugging, suppress: 500)]
    public void P6A_宇宙天箭_判定次数增加(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        _top.P6.宇宙天箭判定次数++;
        if (_top.P6.宇宙天箭判定次数 == 6)
            sa.Method.RemoveDraw("P6A_宇宙天箭_指路_预备.*");
        else if (_top.P6.宇宙天箭判定次数 >= 7)
            sa.Method.RemoveDraw("P6A_宇宙天箭_指路_.*");
        switch (_top.当前阶段)
        {
            case 6.1 when _top.P6.宇宙天箭判定次数 == 7:
                _top.P6.宇宙龙炎绘图开启 = true;
                if (!SpecialMode) return;
                ResetSupportUnitVisibility(sa);
                break;
            case 6.2 when _top.P6.宇宙天箭判定次数 == 5:
                _top.P6.波动炮八方绘图开启 = true;
                if (!SpecialMode) return;
                ResetSupportUnitVisibility(sa);
                break;
        }
    }

    [ScriptMethod(name: "P6A_宇宙天箭_绘图", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31650"],
        userControl: true)]
    public void P6A_宇宙天箭_绘图(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        var runId = _runId;
        int[] inner = [0, 12, 60, 195, 3, 12, 48, 192];
        int[] outer = [0, 12, 15, 51, 204, 48, 192];
        for (var i = 0; i < 8; i++)
        {
            var mask = 1 << i;
            var offset = (2.5f + i / 2 * 5) * (i % 2 == 0 ? -1 : 1);
            var name = $"P6A_宇宙天箭_绘图_{i}";
            sa.DrawRect(new Vector3(80, 0, 100 + offset), 0, int.MaxValue, name + "_横",
                90f.DegToRad(), 0, 0, sa.Data.DefaultDangerColor, update: Update);
            sa.DrawRect(new Vector3(100 + offset, 0, 80), 0, int.MaxValue, name + "_纵",
                0, 0, 0, sa.Data.DefaultDangerColor, update: Update);

            void Update(DrawProperties dp)
            {
                dp.Scale = Vector2.Zero;
                if (runId != _runId || !_top.P6.宇宙天箭类型判断完毕) return;
                var patterns = _top.P6.宇宙天箭是内天箭 ? inner : outer;
                var step = _top.P6.宇宙天箭判定次数;
                if (step < patterns.Length && (patterns[step] & mask) != 0)
                    dp.Scale = new Vector2(5, 60);
            }
        }
    }

    [ScriptMethod(name: "P6A_宇宙天箭_指路", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31650"],
        userControl: true)]
    public async void P6A_宇宙天箭_指路(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        var runId = _runId;
        if (!await WaitUntilConditions([() => _top.P6.宇宙天箭类型判断完毕])) return;
        if (runId != _runId || _top.当前阶段 < 6) return;

        // 以右下为基准
        int[][] 天箭指路图案 =
        [
            [33, 11, 11, 55, 55, 55, 33],   // 内天箭指路图案DPS
            [33, 55, 55, 33, 55, 33, 33],   // 外天箭指路图案DPS
            [33, 11, 11, 33, 53, 88, 38],   // 内天箭指路图案TN
            [33, 55, 55, 33, 88, 38, 38]    // 外天箭指路图案TN
        ];
        var myIndex = sa.GetMyIndex();
        if (myIndex is < 0 or > 7) return;

        for (int i = 0; i < Math.Min(8, sa.Data.PartyList.Count); i++)
        {
            if (!Debugging && i != myIndex) continue;
            var idx = i;
            var owner = sa.Data.PartyList[idx];
            sa.DrawGuidance(owner, Center, 0, int.MaxValue, $"P6A_宇宙天箭_指路_当前_{idx}", sa.Data.DefaultSafeColor, update: dp => Update(dp, idx, false));
            sa.DrawGuidance(Center, Center, 0, int.MaxValue, $"P6A_宇宙天箭_指路_预备_{idx}", sa.Data.DefaultDangerColor, update: dp => Update(dp, idx, true));
        }

        void Update(DrawProperties dp, int playerIndex, bool preview)
        {
            if (runId != _runId || !_top.P6.宇宙天箭类型判断完毕) return;
            int cosmoArrowGuidanceIdx, myRotation;

            bool isFirstCosmoArrow = _top.当前阶段 == 6.1;
            if (isFirstCosmoArrow)
            {
                (cosmoArrowGuidanceIdx, myRotation) = playerIndex switch
                {
                    0 => (2, 2),
                    1 => (0, 0),
                    _ => (0, 3)
                };
            }
            else
            {
                (cosmoArrowGuidanceIdx, myRotation) = playerIndex switch
                {
                    0 => (2, 2),     // MT左上正上
                    1 => (2, 1),     // ST右上正右
                    2 => (2, 3),     // H1左下正左
                    3 => (2, 0),     // H2右下正下
                    4 => (0, 3),     // D1左下
                    5 => (0, 0),     // D2右下
                    6 => (0, 2),     // D3左上
                    7 => (0, 1)      // D4右上
                };
            }
            cosmoArrowGuidanceIdx += _top.P6.宇宙天箭是内天箭 ? 0 : 1;
            var cosmoArrowGuidance = 天箭指路图案[cosmoArrowGuidanceIdx];
            var step = _top.P6.宇宙天箭判定次数;
            if (step >= cosmoArrowGuidance.Length) return;
            var current = GetGuidancePos(cosmoArrowGuidance[step], myRotation);
            if (preview)
            {
                if (step + 1 >= cosmoArrowGuidance.Length) return;
                dp.Position = current;
                dp.TargetPosition = GetGuidancePos(cosmoArrowGuidance[step + 1], myRotation);
            }
            else
            {
                dp.TargetPosition = current;
            }
        }
        Vector3 GetGuidancePos(int gd, int rot)
        {
            var (digitX, digitZ) = (gd.GetDecimalDigit(0), gd.GetDecimalDigit(1));
            var biasX = digitX == 8 ? 0f : (2.5f + (digitX / 2) * 5) * (digitX % 2 == 0 ? -1 : 1);
            var biasZ = digitZ == 8 ? 13f : (2.5f + (digitZ / 2) * 5) * (digitZ % 2 == 0 ? -1 : 1);
            Vector3 guidancePos = new Vector3(100 + biasX, 0, 100 + biasZ).RotateAndExtend(Center, rot * 90f.DegToRad());
            return guidancePos;
        }
    }

    #endregion 宇宙天箭

    #region P6B 解限波动炮

    [ScriptMethod(name: "———————— 《P6B 解限波动炮》 ————————", eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P6B_解限波动炮_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P6B_解限波动炮_分P", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31660"],
        userControl: Debugging)]
    public void P6B_解限波动炮_分P(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        sa.DebugMsg($"当前阶段为：{_top.当前阶段} 解限波动炮");
        _top.P6.ResetAutoAttack(sa, false);
    }

    [ScriptMethod(name: "P6B_解限波动炮_指路场中", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31660"],
        userControl: true)]
    public void P6B_解限波动炮_指路场中(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        sa.DrawGuidance(Center, 0, 10000, $"P6A_解限波动炮_指路场中", sa.Data.DefaultSafeColor);
    }

    [ScriptMethod(name: "P6B_解限波动炮_计算跑动方向", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31661"],
        userControl: Debugging)]
    public void P6B_解限波动炮_计算跑动方向(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        var region = ev.SourcePosition.GetRadian(Center).RadianToRegion(8, isDiagDiv: true);
        if (_top.P6.解限波动炮第一炮方位 == -1)
        {
            _top.P6.解限波动炮第一炮方位 = region;
        }
        else if (!_top.P6.解限波动炮方向判断完毕)
        {
            var diff = _top.P6.解限波动炮第一炮方位 - region;
            _top.P6.解限波动炮是顺时针 = diff is 1 or -7;
            _top.P6.解限波动炮方向判断完毕 = true;
            _top.P6.解限波动炮跑动方向绘图 = true;
        }
    }

    [ScriptMethod(name: "P6B_解限波动炮_跑动方向绘图", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31660"],
        userControl: true)]
    public async void P6B_解限波动炮_跑动方向绘图(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        if (!await WaitUntilConditions([() => _top.P6.解限波动炮跑动方向绘图], timeoutMs: 10000)) return;
        DrawCannonRoute(false);
        if (!await WaitUntilConditions([() => _top.P6.脚下出现黄圈], timeoutMs: 20000)) return;
        DrawCannonRoute(true);
        if (_top.当前阶段 == 6.1)  // 跟八方波动炮
        {
            if (!await WaitUntilConditions([() => _top.P6.波动炮八方绘图开启], timeoutMs: 20000)) return;
            sa.Method.RemoveDraw($"P6B_解限波动炮_跑动方向绘图.*");

            List<int> partySpreadRegion = [4, 2, 6, 0, 7, 1, 5, 3];
            var pos = new Vector3(100, 0, 114f).RotateAndExtend(Center, partySpreadRegion[sa.GetMyIndex()] * 45f.DegToRad());
            sa.DrawGuidance(pos, 0, 20000, $"P6_波动炮_八方指路", sa.Data.DefaultSafeColor);
            for (int i = 0; i < 8; i++)
            {
                var dp = sa.DrawLine(Center, 0, 0, 20000, $"P6_波动炮_指引线{i}", partySpreadRegion[i] * 45f.DegToRad(), 40f, 20f, sa.Data.DefaultDangerColor, draw: false);
                dp.Color = i switch
                {
                    0 or 1 => new Vector4(0.1f, 0.1f, 1, 1),
                    2 or 3 => new Vector4(0.1f, 1f, 0.1f, 1),
                    _ => new Vector4(1, 0.1f, 0.1f, 1),
                };
                sa.Method.SendDraw(DrawModeEnum.Vfx, DrawTypeEnum.Line, dp);
            }
        }

        void DrawCannonRoute(bool isSafe)
        {
            var isCw = _top.P6.解限波动炮是顺时针;
            var startRegion = (_top.P6.解限波动炮第一炮方位 + (isCw ? 1 : -1) + 8) % 8;
            var startDonutRad = (_top.P6.解限波动炮第一炮方位 * 45f).DegToRad();
            var startLineRad = (startRegion * 45f).DegToRad() + (isCw ? 22.5f : -22.5f).DegToRad();

            sa.DebugMsg($"开始画波动炮路径，isCW {isCw}，startRegion {startRegion}，startDonutRad {startDonutRad.RadToDeg()}，startLineRad {startLineRad.RadToDeg()}");

            var dp1 = sa.DrawRect(Center, 0, 0, 20000, $"P6B_解限波动炮_跑动方向绘图_直线_{isSafe}",
                startLineRad, 2f, 15f, (isSafe) ? sa.Data.DefaultSafeColor : sa.Data.DefaultDangerColor, draw: false);
            var dp2 = sa.DrawFan(Center, 0, 0, 20000, $"P6B_解限波动炮_跑动方向绘图_路径_{isSafe}",
                135f.DegToRad(), startDonutRad, 15f, 13f, (isSafe) ? sa.Data.DefaultSafeColor : sa.Data.DefaultDangerColor, draw: false);
            dp1.Color = dp1.Color.WithW(3f);
            dp2.Color = dp2.Color.WithW(3f);
            sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Rect, dp1);
            sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Donut, dp2);

            sa.Method.RemoveDraw($"P6B_解限波动炮_跑动方向绘图_路径_{!isSafe}");
            sa.Method.RemoveDraw($"P6B_解限波动炮_跑动方向绘图_直线_{!isSafe}");
        }
    }

    [ScriptMethod(name: "P6B_解限波动炮_脚底黄圈", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31663"],
        userControl: Debugging, suppress: 500)]
    public void P6B_解限波动炮_脚底黄圈(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        _top.P6.玩家脚下黄圈轮数++;
        switch (_top.P6.玩家脚下黄圈轮数)
        {
            case 1:
                _top.P6.脚下出现黄圈 = true;
                sa.Method.RemoveDraw($"P6A_解限波动炮_指路场中");
                break;
            case 4:
                _top.P6.脚下出现黄圈 = false;
                _top.P6.解限波动炮跑动方向绘图 = false;
                break;
        }

        switch (_top.当前阶段)
        {
            case 6.1 when _top.P6.玩家脚下黄圈轮数 == 5:
                _top.P6.波动炮八方绘图开启 = true;
                break;
            case 6.2 when _top.P6.玩家脚下黄圈轮数 == 6:
                _top.P6.宇宙龙炎绘图开启 = true;
                break;
        }
    }

    #endregion 解限波动炮

    #region P6C 宇宙流星

    [ScriptMethod(name: "———————— 《P6C 宇宙流星》 ————————", eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void P6C_宇宙流星_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "P6C_宇宙流星_分P", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31664"],
        userControl: Debugging)]
    public void P6C_宇宙流星_分P(Event ev, ScriptAccessory sa)
    {
        _top.当前阶段 = 6.3;
        _top.P6.ResetAutoAttack(sa, true);
        sa.DebugMsg($"当前阶段为：{_top.当前阶段}");
    }

    [ScriptMethod(name: "P6C_宇宙流星_指路场中与后续八方", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31664"],
        userControl: true)]
    public void P6C_宇宙流星_指路场中与后续八方(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        sa.DrawGuidance(Center, 0, 10000, $"P6C_宇宙流星_指路场中与后续八方", sa.Data.DefaultSafeColor);
        List<int> partySpreadRegion = [5, 2, 6, 0, 7, 1, 4, 3];
        var pos = new Vector3(100, 0, 114f).RotateAndExtend(Center, partySpreadRegion[sa.GetMyIndex()] * 45f.DegToRad());
        sa.DrawGuidance(Center, pos, 0, 20000, $"P6C_宇宙流星_指路场中与后续八方", sa.Data.DefaultDangerColor);
    }

    [ScriptMethod(name: "P6C_宇宙流星_删除场中指路", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31666"],
        userControl: Debugging, suppress: 500)]
    public void P6C_宇宙流星_删除场中指路(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        sa.Method.RemoveDraw($"P6C_宇宙流星_指路场中与后续八方");
    }

    [ScriptMethod(name: "P6C_宇宙流星_八方指路", eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:31666"],
        userControl: true, suppress: 500)]
    public void P6C_宇宙流星_八方指路(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        List<int> partySpreadRegion = [5, 2, 6, 0, 7, 1, 4, 3];
        var pos = new Vector3(100, 0, 114f).RotateAndExtend(Center, partySpreadRegion[sa.GetMyIndex()] * 45f.DegToRad());
        sa.DrawGuidance(pos, 0, 20000, $"P6C_宇宙流星_八方指路", sa.Data.DefaultSafeColor);
        for (int i = 0; i < 8; i++)
        {
            var dp = sa.DrawLine(Center, 0, 0, 20000, $"P6C_宇宙流星_指引线{i}", partySpreadRegion[i] * 45f.DegToRad(), 40f, 20f, sa.Data.DefaultDangerColor, draw: false);
            dp.Color = i switch
            {
                0 or 1 => new Vector4(0.1f, 0.1f, 1, 1),
                2 or 3 => new Vector4(0.1f, 1f, 0.1f, 1),
                _ => new Vector4(1, 0.1f, 0.1f, 1),
            };
            sa.Method.SendDraw(DrawModeEnum.Vfx, DrawTypeEnum.Line, dp);
        }
    }

    [ScriptMethod(name: "P6C_宇宙流星_删除八方指路与指引线", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:32699"],
        userControl: Debugging, suppress: 500)]
    public void P6C_宇宙流星_删除八方指路与指引线(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        sa.Method.RemoveDraw($"P6C_宇宙流星_八方指路");
        sa.Method.RemoveDraw($"P6C_宇宙流星_指引线.*");
    }

    [ScriptMethod(name: "P6C_宇宙流星_陨石目标收集", eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:015A"],
        userControl: Debugging)]
    public void P6C_宇宙流星_陨石目标收集(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        lock (_top.P6.陨石目标)
        {
            int target = sa.GetPlayerIdIndex((uint)ev.TargetId);
            if (target < 0 || target >= 8 || _top.P6.陨石目标.Count >= 3 || _top.P6.陨石目标.Contains(target)) return;
            _top.P6.陨石目标.Add(target);
            if (_top.P6.陨石目标.Count < 3) return;
            _top.P6.陨石目标收集完毕 = true;
        }
    }

    [ScriptMethod(name: "P6C_宇宙流星_陨石目标连线", eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:015A"],
        userControl: Debugging, suppress: 500)]
    public async void P6C_宇宙流星_陨石目标连线(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        if (!await WaitUntilConditions([() => _top.P6.陨石目标收集完毕])) return;

        var dp1 = sa.DrawGuidance(sa.Data.PartyList[_top.P6.陨石目标[0]], sa.Data.PartyList[_top.P6.陨石目标[1]],
            0, 10000, $"P6C_宇宙流星_陨石目标连线与指路01", sa.Data.DefaultSafeColor, draw: false);
        var dp2 = sa.DrawGuidance(sa.Data.PartyList[_top.P6.陨石目标[1]], sa.Data.PartyList[_top.P6.陨石目标[2]],
            0, 10000, $"P6C_宇宙流星_陨石目标连线与指路12", sa.Data.DefaultSafeColor, draw: false);
        var dp3 = sa.DrawGuidance(sa.Data.PartyList[_top.P6.陨石目标[2]], sa.Data.PartyList[_top.P6.陨石目标[0]],
            0, 10000, $"P6C_宇宙流星_陨石目标连线与指路20", sa.Data.DefaultSafeColor, draw: false);
        dp1.Color = new Vector4(0f, 0f, 0f, 3f);
        dp2.Color = new Vector4(0f, 0f, 0f, 3f);
        dp3.Color = new Vector4(0f, 0f, 0f, 3f);
        sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Line, dp1);
        sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Line, dp2);
        sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Line, dp3);
        dp1.Color = new Vector4(1f, 1f, 0f, 1f);
        dp2.Color = new Vector4(1f, 1f, 0f, 1f);
        dp3.Color = new Vector4(1f, 1f, 0f, 1f);
        sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Line, dp1);
        sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Line, dp2);
        sa.Method.SendDraw(DrawModeEnum.Imgui, DrawTypeEnum.Line, dp3);
    }

    [ScriptMethod(name: "P6C_宇宙流星_陨石指路", eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:015A"],
        userControl: Debugging, suppress: 500)]
    public async void P6C_宇宙流星_陨石指路(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        if (!await WaitUntilConditions([() => _top.P6.陨石目标收集完毕])) return;

        // 人群安全区
        var crowdSafeRegion = _top.P6.陨石目标.Contains(6) ? 0 : 2;

        if (_top.P6.陨石目标.Contains(sa.GetMyIndex()))
        {
            // 陨石目标包含自身，则画危险区与指引线

            sa.DrawFan(Center, 0, 20000, $"P6C_宇宙流星_人群安全区示意",
                150f.DegToRad(), crowdSafeRegion * 90f.DegToRad(), 30f, 0f, sa.Data.DefaultDangerColor);

            for (int i = 0; i < 3; i++)
            {
                sa.DrawLine(Center, 0, 0, 20000, $"P6C_宇宙流星_陨石指引线{i}",
                    (i - 1) * 90f.DegToRad(), 40f, 20f, sa.Data.DefaultSafeColor);
            }
        }
        else
        {
            sa.DrawGuidance(new Vector3(100, 0, 114.5f).RotateAndExtend(Center, crowdSafeRegion * 90f.DegToRad()), 0,
                20000, $"P6C_宇宙流星_陨石指路", sa.Data.DefaultSafeColor);
        }
    }

    [ScriptMethod(name: "P6C_宇宙流星_删除宇宙流星绘图", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31668"],
        userControl: Debugging, suppress: 500)]
    public void P6C_宇宙流星_删除宇宙流星绘图(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        _top.P6.陨石目标收集完毕 = false;
        _top.P6.Reset(sa);
        sa.Method.RemoveDraw(".*");
    }

    [ScriptMethod(name: "P6C_宇宙流星_机制结束后", eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:31668"],
        userControl: true, suppress: 500)]
    public void P6C_宇宙流星_机制结束后(Event ev, ScriptAccessory sa)
    {
        if (_top.当前阶段 < 6) return;
        // 如果全员存活
        foreach (var member in sa.Data.PartyList)
        {
            var obj = sa.GetById(member);
            if (obj == null) return;
            if (obj.IsDead) return;
        }
        sa.Method.TextInfo($"超越极限，迎接胜利吧！", 2000);
    }

    #endregion 宇宙流星

    private class P6StateParams
    {
        public ulong BossId = 0;
        public bool 启用普攻提示;

        public bool 宇宙天箭是内天箭 = false;
        public bool 宇宙天箭类型判断完毕 = false;
        public int 宇宙天箭判定次数 = 0;

        public int 解限波动炮第一炮方位 = -1;
        public bool 解限波动炮是顺时针 = false;
        public int 玩家脚下黄圈轮数 = 0;
        public bool 解限波动炮方向判断完毕 = false;

        public int 波动炮判定次数 = 0;

        public List<int> 陨石目标 = [];

        public volatile bool 宇宙天箭读条开始;
        public volatile bool 宇宙龙炎绘图开启;
        public volatile bool 波动炮八方绘图开启;
        public volatile bool 解限波动炮跑动方向绘图;
        public volatile bool 脚下出现黄圈;
        public volatile bool 波动炮分摊绘图开启;
        public volatile bool 陨石目标收集完毕;

        public void Reset(ScriptAccessory sa)
        {
            BossId = 0;
            陨石目标收集完毕 = false;
            陨石目标 = [];
            ResetAutoAttack(sa, true);
            ResetCosmoArrow(sa);
            ResetUnlimitedWaveCannon();
            ResetSpreadWaveCannon();
        }

        public void ResetAutoAttack(ScriptAccessory sa, bool disable)
        {
            if (disable) 启用普攻提示 = false;
            sa.Method.RemoveDraw("P6_普通攻击绘图.*");
        }

        public void ResetCosmoArrow(ScriptAccessory sa)
        {
            宇宙天箭是内天箭 = false;
            宇宙天箭类型判断完毕 = false;
            宇宙天箭判定次数 = 0;
            sa.Method.RemoveDraw("P6A_宇宙天箭_.*");
        }

        public void ResetUnlimitedWaveCannon()
        {
            解限波动炮第一炮方位 = -1;
            解限波动炮是顺时针 = false;
            玩家脚下黄圈轮数 = 0;
            解限波动炮方向判断完毕 = false;
        }

        public void ResetSpreadWaveCannon()
        {
            波动炮判定次数 = 0;
        }

    }
}