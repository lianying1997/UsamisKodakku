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
    private IGameObject? 查找并记录双塔尼亚(ScriptAccessory sa, bool requireTargetable = true)
    {
        var cachedId = _ucob.P1.双塔尼亚_ObjId;
        if (cachedId != 0 &&
            sa.GetById(cachedId) is { DataId: 8159 } cached &&
            cached.IsValid() &&
            (!requireTargetable || cached.IsTargetable))
        {
            return cached;
        }

        var boss = sa.Data.Objects.FirstOrDefault(o =>
            o is { DataId: 8159 } &&
            o.IsValid() &&
            (!requireTargetable || o.IsTargetable));
        if (boss != null)
            _ucob.P1.双塔尼亚_ObjId = boss.GameObjectId;
        return boss;
    }

    private IGameObject? 从事件获取双塔尼亚(Event ev, ScriptAccessory sa)
    {
        if (sa.GetById(ev.SourceId) is { DataId: 8159 } sourceObj && sourceObj.IsValid())
            return sourceObj;
        if (sa.GetById(ev.TargetId) is { DataId: 8159 } targetObj && targetObj.IsValid())
            return targetObj;
        return null;
    }

    private async void 初始化双塔尼亚Async(ScriptAccessory sa, int runId, int timeoutMs = 10000, int intervalMs = 200)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        while (Environment.TickCount64 < deadline)
        {
            if (_runId != runId || _ucob.当前阶段 > 1999) return;
            var boss = 查找并记录双塔尼亚(sa, requireTargetable: true);
            if (boss != null)
                return;
            await Task.Delay(intervalMs);
        }
    }

    #region 通用 双塔尼亚

    [ScriptMethod(name: "=============《通用 双塔尼亚》=============",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void 双塔尼亚_分割线(Event ev, ScriptAccessory sa)
    {
    }
    
    [ScriptMethod(name: "GEN_旋风预警", 
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(9898|9906)$"],
        userControl: true)]
    public void GEN_旋风预警(Event ev, ScriptAccessory sa)
    {
        var destroyMs = ev.ActionId == 9898 ? 2000 : 5500;
        for (var i = 0; i < sa.Data.PartyList.Count; i++)
            sa.DrawCircle(sa.Data.PartyList[i], 0, destroyMs, $"GEN_{_ucob.当前阶段}_旋风{i}",
                1.5f, sa.Data.DefaultDangerColor.WithW(2), byTime: true);

        var txt = _ucob.当前阶段 < 1000 ? "旋风 -> 分摊" : "旋风旋风";
        var ttstxt = _ucob.当前阶段 < 1000 ? "旋风然后分摊" : "旋风旋风";
        
        sa.TextInfo(txt, destroyMs: 2000, isWarning: true);
        sa.TTS(ttstxt);
    }
    
    [ScriptMethod(name: "GEN_旋风危险区", 
        eventType: EventTypeEnum.ObjectChanged, eventCondition: ["DataId:2001168", "Operate:Add"],
        userControl: true)]
    public void GEN_旋风危险区(Event ev, ScriptAccessory sa)
    {
        sa.DrawCircle(ev.SourcePosition, 0, 7000, $"GEN_旋风危险区", 1.25f, new Vector4(1, 0, 0, 4));
    }
        
    [ScriptMethod(name: "GEN_黑球路径", 
        eventType: EventTypeEnum.AddCombatant, eventCondition: ["DataId:8160"],
        userControl: true)]
    public void GEN_黑球路径(Event ev, ScriptAccessory sa)
    {
        var sid = ev.SourceId;
        var dp = sa.DrawLine(sid, 0, 3500, 10000, $"GEN_黑球路径{sid}",
            0, 2f, 6f, new Vector4(1, 1, 0, 3), draw: false);
        sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Rect, dp);
        sa.DrawArrow(sid, 0, 3500, 10000, $"GEN_黑球路径{sid}", 0, 1f, 5.5f, new Vector4(0, 0, 1, 1));
    }
    
    [ScriptMethod(name: "GEN_拘束器内黑球爆炸范围",
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:9902"],
        userControl: Debugging)]
    public void GEN_拘束器内黑球爆炸范围(Event ev, ScriptAccessory sa)
    {
        for (int i = 0; i < _ucob.拘束器坐标.Count; i++)
        {
            var destroyMs = _ucob.当前阶段.GetDecimalDigit(3) == 3 ? 3500 : 10000;
            sa.DrawCircle(_ucob.拘束器坐标[i], 3500, destroyMs, $"GEN_拘束器内黑球爆炸范围{i}", 8f, new Vector4(1, 1, 0, 0.4f));
        }
    }

    [ScriptMethod(name: "GEN_黑球爆炸范围删除",
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9903", "TargetIndex:1"],
        userControl: Debugging)]
    public void GEN_黑球爆炸范围删除(Event ev, ScriptAccessory sa)
    {
        var sid = ev.SourceId;
        var tid = ev.TargetId;
        var spos = ev.SourcePosition;

        int minIdx = _ucob.获得最近拘束器序列(spos);
        sa.Method.RemoveDraw($"GEN_黑球路径{sid}.*");
        sa.Method.RemoveDraw($".*_{_ucob.当前阶段}_黑球搭档连线.*");
        if (_ucob.当前阶段 != 3500)
            sa.Method.RemoveDraw($"GEN_拘束器内黑球爆炸范围{minIdx}.*");

        var tidx = sa.GetPlayerIdIndex((uint)tid);
        if (!sa.IsValidPartyIndex(tidx)) return;
        _pd[tidx] = 0;
        sa.Method.RemoveDraw($".*_{_ucob.当前阶段}_黑球指路{tidx}.*");
    }
    
    [ScriptMethod(name: "GEN_删除旋风绘图",
        eventType: EventTypeEnum.ActionEffect,
        eventCondition: ["ActionId:regex:^(9898)$", "TargetIndex:1"],
        userControl: Debugging)]
    public void GEN_删除旋风绘图(Event ev, ScriptAccessory sa)
    {
        sa.Method.RemoveDraw(@"GEN_\d{4}_旋风[0-9].*");
    }
    
    [ScriptMethod(name: "GEN_删除垂直下落绘图",
        eventType: EventTypeEnum.ActionEffect,
        eventCondition: ["ActionId:regex:^(9896)$", "TargetIndex:1"],
        userControl: Debugging)]
    public void GEN_删除垂直下落绘图(Event ev, ScriptAccessory sa)
    {
        sa.Method.RemoveDraw(@"GEN_\d{4}_垂直下落.*");
    }
    
    [ScriptMethod(name: "GEN_删除液体地狱绘图",
        eventType: EventTypeEnum.ActionEffect,
        eventCondition: ["ActionId:regex:^(9901)$", "TargetIndex:1"],
        userControl: Debugging)]
    public void GEN_删除液体地狱绘图(Event ev, ScriptAccessory sa)
    {
        _ucob.液体地狱判定次数++;
        sa.DebugMsg($"液体地狱判定次数 {_ucob.液体地狱判定次数}");
        if (_ucob.液体地狱判定次数 < 5) return;
        _ucob.液体地狱判定次数 = 0;
        sa.Method.RemoveDraw(@"GEN_\d{4}_液体地狱.*");
    }
    
    [ScriptMethod(name: "GEN_黑球点名记录", 
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0076"], 
        userControl: Debugging)]
    public void GEN_黑球点名记录(Event ev, ScriptAccessory sa)
    {
        lock (_stateLock)
        {
            var tidx = sa.GetPlayerIdIndex((uint)ev.TargetId);
            if (!sa.IsValidPartyIndex(tidx)) return;
            _pd.AddPriority(tidx, 100);
        }
    }
    
    [ScriptMethod(name: "GEN_火球分摊范围", 
        eventType: EventTypeEnum.TargetIcon, eventCondition: ["Id:0075"],
        userControl: true)]
    public void GEN_火球分摊范围(Event ev, ScriptAccessory sa)
    {
        sa.DrawCircle(ev.TargetId, 0, 20000, $"GEN_双塔火球分摊范围", 4f, new Vector4(0.3f, 1, 0.3f, 1));
        if (_ucob.当前阶段 < 3000) return;
        sa.TextInfo("火球分摊");
        sa.TTS("火球分摊");
        if (!SpecialMode) return;
        sa.DrawLockOn(ev.TargetId, 383, 100, 5000, 2f);
    }

    [ScriptMethod(name: "GEN_火球分摊范围删除", 
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:9900", "TargetIndex:1"], 
        userControl: Debugging)]
    public void GEN_火球分摊范围删除(Event ev, ScriptAccessory sa)
    {
        sa.Method.RemoveDraw($"GEN_双塔火球分摊范围");
    }
    
    [ScriptMethod(name: "GEN_液体地狱随机火圈范围",
        eventType: EventTypeEnum.ActionEffect, 
        eventCondition: ["ActionId:regex:^(9901)$", "TargetIndex:1"],
        userControl: true)]
    public async void GEN_液体地狱随机火圈范围(Event ev, ScriptAccessory sa)
    {
        if (_ucob.当前阶段.GetDecimalDigit(3) == 3) return;
        
        if (!await WaitUntilConditions(
            conditions:
            [
                () => _ucob.当前阶段 >= 1999 ||
                      (_ucob.P1.技能循环轴[_ucob.P1.技能序号] is TwinTaniaSkills.液体地狱 or TwinTaniaSkills.液体地狱随机),
                () => _ucob.液体地狱判定次数 == 1
            ])) return;
        
        var color = new Vector4(0.3f, 0.7f, 1, 1.5f);
        sa.DrawCircle(ev.TargetId, 0, 10000, $"GEN_{_ucob.当前阶段}_液体地狱随机火圈范围", 5f, color);
    }
    
    private async void 液体地狱引导范围绘图(ScriptAccessory sa, bool phaseKeep)
    {
        if (_ucob.当前阶段 < 1999)
        {
            // 加一层当前阶段判断保护
            var lastPhase = _ucob.当前阶段;
            if (!await WaitUntilConditions(
                conditions:
                [
                    () => _ucob.P1.技能循环轴[_ucob.P1.技能序号] == TwinTaniaSkills.液体地狱,
                ])) return;
            if (phaseKeep && _ucob.当前阶段 != lastPhase) return;
        }
    
        var bossObj = 查找并记录双塔尼亚(sa, requireTargetable: true) ?? 查找并记录双塔尼亚(sa, requireTargetable: false);
        if (bossObj == null) return;

        var color = new Vector4(0.3f, 0.3f, 1, 4f);
        sa.DrawDonut(bossObj.GameObjectId, 0, 20000, $"GEN_{_ucob.当前阶段}_液体地狱引导范围", 16.5f, 15f, color);

        var biasRole = _ucob.当前阶段 == 4000 ? 6 : 3;
        var ttsStr = sa.GetMyIndex() != biasRole ? "环内躲避" : "环外引导";
        sa.TextInfo($"{ttsStr} 液体地狱", destroyMs: 1500);
        sa.TTS(ttsStr);
        
        // 液体地狱预警
        var color2 = new Vector4(0.3f, 0.7f, 1, 1.5f);
        for (int i = 0; i < sa.Data.PartyList.Count; i++)
        {
            if (sa.GetById(sa.Data.PartyList[i]) is not { } obj) continue;
            
            var draw = sa.DrawCircle(sa.Data.PartyList[i], 0, 20000, 
                $"GEN_{_ucob.当前阶段}_液体地狱预警{i}", 6f, color2, draw: false);
            
            sa.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Circle, draw, dp =>
            {
                var distance = Vector3.Distance(obj.Position, bossObj.Position);
                dp.Scale = distance > 15 ? new Vector2(5) : new Vector2(0);
            });
        }
    }
    
    #endregion 通用 双塔尼亚

    #region 通用 奈尔

    [ScriptMethod(name: "=============《通用 奈尔》=============",
        eventType: EventTypeEnum.NpcYell, eventCondition: ["HelloayaWorld:asdf"],
        userControl: true)]
    public void 奈尔_分割线(Event ev, ScriptAccessory sa)
    {
    }

    [ScriptMethod(name: "GEN_超新星（黑泥）危险范围", 
        eventType: EventTypeEnum.ObjectChanged, eventCondition: ["DataId:2003393", "Operate:Add"],
        userControl: true)]
    public void GEN_超新星危险范围(Event ev, ScriptAccessory sa)
    {
        sa.DrawCircle(ev.SourcePosition, 0, 15000, $"GEN_超新星危险位置", 5f, new Vector4(1, 0, 0, 3));
    }
    
    [ScriptMethod(name: "GEN_台词连续技范围删除", 
        eventType: EventTypeEnum.ActionEffect, eventCondition: ["ActionId:regex:^(992[01]|991[5678])$", "TargetIndex:1"], 
        userControl: Debugging)]
    public void GEN_台词连续技范围删除(Event ev, ScriptAccessory sa)
    {
        var aid = ev.ActionId;
        var tidx = -1;
        if (aid == 9920)
        {
            tidx = sa.GetPlayerIdIndex((uint)ev.TargetId);
            if (!sa.IsValidPartyIndex(tidx)) return;
        }
        var skillStr = aid switch
        {
            9915 => "钢铁",
            9916 => "月环",
            9917 => "分摊",
            9918 => "凶鸟冲",
            9920 => $"陨石流{tidx}",
            9921 => "月华冲",
            _ => ""
        };
        if (skillStr == "") return;
        sa.Method.RemoveDraw(@$"GEN_\d{{4}}_台词{skillStr}");
    }
    
    [ScriptMethod(name: "GEN_小龙俯冲范围", 
        eventType: EventTypeEnum.StartCasting, eventCondition: ["ActionId:regex:^(993[12345])$"],
        userControl: true)]
    public void GEN_小龙俯冲范围(Event ev, ScriptAccessory sa)
    {
        var sid = ev.SourceId;
        sa.DrawRect(ev.SourceId, 0, 0, 4000, $"GEN_{_ucob.当前阶段}_小龙俯冲范围_{sid}", 
            0, 20, 60, sa.Data.DefaultDangerColor.WithW(1.5f), true);
        
        if (_ucob.当前阶段 != 2010) return;
        sa.Method.RemoveDraw($"P2C_{_ucob.当前阶段}_小龙俯冲引导时范围_{sid}");
        sa.Method.RemoveDraw($"P2C_{_ucob.当前阶段}_小龙俯冲引导位置指路_{sid}");
    }
    
    #endregion 通用 奈尔

    private partial class RuntimeParams
    {
        public int 当前阶段 = 0;
        public List<Vector3> 拘束器坐标 = [];
        public Vector3 拉怪位置 = Vector3.Zero;
        public int 液体地狱判定次数 = 0;

        public int 获得最近拘束器序列(Vector3 spos)
        {
            int minIdx = 0;
            float minLength = 999f;
            for (int i = 0; i < 拘束器坐标.Count; i++)
            {
                float length = 拘束器坐标[i].GetLength(spos);
                if (length < minLength)
                {
                    minLength = length;
                    minIdx = i;
                }
            }
            return minIdx;
        }

        public int 求解拉怪位置()
        {
            if (拘束器坐标.Count != 3) return -1;
            var rad0 = 拘束器坐标[0].GetRadian(UcobReborn.Center);
            var rad1 = 拘束器坐标[1].GetRadian(UcobReborn.Center);
            var rad = MathF.Atan2(MathF.Sin(rad0) + MathF.Sin(rad1), MathF.Cos(rad0) + MathF.Cos(rad1));
            拉怪位置 = new Vector3(0, 0, 15f).RotateAndExtend(UcobReborn.Center, rad);
            return 0;
        } 
    }
}

internal static class UcobExtension
{
    public static bool IsValidPartyIndex(this ScriptAccessory sa, int index)
    {
        return index >= 0 && index < sa.Data.PartyList.Count;
    }
}
