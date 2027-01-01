using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace PrisonerManagementPanel.Patch;

// 拖拽状态机：收集表头 rect，处理鼠标事件，绘制反馈
public static class PrisonerColumnDragState
{
    private enum Phase
    {
        Idle,
        Candidate,
        Dragging
    }

    private sealed class HeaderInfo
    {
        public string DefName;
        public Rect Rect;
    }

    private const float DragThreshold = 5f;

    private static readonly List<HeaderInfo> _collectedHeaders = new List<HeaderInfo>();
    private static int _collectedFrame = -1;

    private static Phase _phase = Phase.Idle;
    private static string _dragDefName;
    private static Vector2 _dragStartPos;
    private static int _targetIndex;

    public static bool IsDragging => _phase == Phase.Dragging;

    public static void Collect(string defName, Rect rect)
    {
        if (Time.frameCount != _collectedFrame)
        {
            _collectedFrame = Time.frameCount;
            _collectedHeaders.Clear();
        }

        HeaderInfo existing = _collectedHeaders.FirstOrDefault(h => h.DefName == defName);
        if (existing != null)
        {
            existing.Rect = rect;
            return;
        }

        _collectedHeaders.Add(new HeaderInfo { DefName = defName, Rect = rect });
    }

    public static void ProcessEvents(MainTabWindow_PrisonersTab window)
    {
        Event evt = Event.current;
        if (evt == null)
        {
            return;
        }

        switch (evt.type)
        {
            case EventType.MouseDown:
                if (evt.button == 0)
                {
                    HeaderInfo hit = GetHeaderAt(evt.mousePosition);
                    if (hit != null)
                    {
                        _phase = Phase.Candidate;
                        _dragDefName = hit.DefName;
                        _dragStartPos = evt.mousePosition;
                    }
                }

                break;
            case EventType.MouseDrag:
                if (_phase == Phase.Candidate
                    && Vector2.Distance(evt.mousePosition, _dragStartPos) > DragThreshold)
                {
                    _phase = Phase.Dragging;
                }

                if (_phase == Phase.Dragging)
                {
                    _targetIndex = ComputeTargetIndex(evt.mousePosition.x);
                }

                break;
            case EventType.MouseUp:
                if (evt.button == 0)
                {
                    if (_phase == Phase.Dragging)
                    {
                        ApplyReorder(window);
                        evt.Use();
                    }

                    _phase = Phase.Idle;
                    _dragDefName = null;
                }

                break;
        }
    }

    public static void DrawFeedback()
    {
        if (_phase != Phase.Dragging || Event.current == null || Event.current.type != EventType.Repaint)
        {
            return;
        }

        if (_collectedHeaders.Count == 0)
        {
            return;
        }

        _targetIndex = Math.Min(_targetIndex, _collectedHeaders.Count);
        Rect first = _collectedHeaders[0].Rect;
        float lineX = _targetIndex >= _collectedHeaders.Count
            ? _collectedHeaders[_collectedHeaders.Count - 1].Rect.xMax
            : _collectedHeaders[_targetIndex].Rect.x;

        Color previousColor = GUI.color;
        GUI.color = new Color(0.5f, 0.85f, 1f);
        Widgets.DrawLineVertical(lineX, first.y, first.height);
        GUI.color = previousColor;

        string label = GetDragLabel(_dragDefName);
        Vector2 mouse = Event.current.mousePosition;
        Rect labelRect = new Rect(
            Mathf.Min(mouse.x + 16f, UI.screenWidth - 220f),
            mouse.y + 16f,
            200f,
            24f);
        Widgets.DrawAltRect(labelRect);
        Text.Font = GameFont.Small;
        Widgets.Label(labelRect.ContractedBy(4f), label);
    }

    // 拖拽回显用本地化列名：无 label 的列（如原版 Pregnant/Gender）走菜单同款特殊键，表头本身保持原版显示
    private static string GetDragLabel(string defName)
    {
        if (defName == PrisonerManagementPanelSettings.PregnantColumnDefName)
        {
            return "PrisonerColumns_Pregnant".Translate();
        }

        if (defName == "Gender")
        {
            return "PrisonerColumns_Gender".Translate();
        }

        PawnColumnDef def = DefDatabase<PawnColumnDef>.GetNamedSilentFail(defName);
        if (def == null)
        {
            return defName;
        }

        if (!def.label.NullOrEmpty())
        {
            return def.label;
        }

        if (!def.headerTip.NullOrEmpty())
        {
            return def.headerTip;
        }

        return defName;
    }

    private static HeaderInfo GetHeaderAt(Vector2 position)
    {
        foreach (HeaderInfo header in _collectedHeaders)
        {
            if (header.Rect.Contains(position))
            {
                return header;
            }
        }

        return null;
    }

    private static int ComputeTargetIndex(float mouseX)
    {
        for (int i = 0; i < _collectedHeaders.Count; i++)
        {
            if (mouseX < _collectedHeaders[i].Rect.center.x)
            {
                return i;
            }
        }

        return _collectedHeaders.Count;
    }

    private static void ApplyReorder(MainTabWindow_PrisonersTab window)
    {
        PrisonerManagementPanelSettings settings = PrisonerManagementPanelMod.Settings;
        if (settings == null || _dragDefName == null)
        {
            return;
        }

        settings.EnsureColumnsInitialized();

        List<string> visibleOrder = _collectedHeaders.Select(h => h.DefName).ToList();
        int fromIndex = visibleOrder.IndexOf(_dragDefName);
        if (fromIndex < 0)
        {
            return;
        }

        int insertIndex = Math.Min(_targetIndex, visibleOrder.Count);
        if (insertIndex > fromIndex)
        {
            insertIndex--;
        }

        if (insertIndex == fromIndex)
        {
            return;
        }

        visibleOrder.RemoveAt(fromIndex);
        visibleOrder.Insert(insertIndex, _dragDefName);

        // 全量列序中仅替换可见列的槽位，隐藏列保持原位置
        var visibleSet = new HashSet<string>(visibleOrder);
        var replacementQueue = new Queue<string>(visibleOrder);
        for (int i = 0; i < settings.prisonerColumnOrder.Count; i++)
        {
            if (visibleSet.Contains(settings.prisonerColumnOrder[i]) && replacementQueue.Count > 0)
            {
                settings.prisonerColumnOrder[i] = replacementQueue.Dequeue();
            }
        }

        settings.Write();
        window?.Notify_PawnsChanged();
    }
}

[HarmonyPatch(typeof(PawnColumnWorker), nameof(PawnColumnWorker.DoHeader))]
public static class PawnColumnWorker_HeaderCollect_Patch
{
    static void Postfix(PawnColumnWorker __instance, Rect rect, PawnTable table)
    {
        if (table is not PawnTable_Prisoners)
        {
            return;
        }

        if (Event.current == null || Event.current.type != EventType.Repaint)
        {
            return;
        }

        PawnColumnDef def = __instance.def;
        if (!PrisonerManagementPanelSettings.IsManageableColumn(def))
        {
            return;
        }

        PrisonerColumnDragState.Collect(def.defName, rect);
    }
}

[HarmonyPatch(typeof(PawnColumnWorker), "HeaderClicked")]
public static class PawnColumnWorker_HeaderClicked_Patch
{
    public static readonly List<string> PendingColumnRemovals = new List<string>();

    static bool Prefix(PawnColumnWorker __instance, Rect headerRect, PawnTable table)
    {
        if (Event.current == null || Event.current.button != 1 || Event.current.shift)
        {
            return true;
        }

        if (table is not PawnTable_Prisoners)
        {
            return true;
        }

        PawnColumnDef def = __instance.def;
        if (def == null
            || def.defName == PrisonerManagementPanelSettings.LabelColumnDefName
            || !PrisonerManagementPanelSettings.IsManageableColumn(def))
        {
            return true;
        }

        if (!Mouse.IsOver(headerRect))
        {
            return true;
        }

        if (!PendingColumnRemovals.Contains(def.defName))
        {
            PendingColumnRemovals.Add(def.defName);
        }

        return false;
    }
}

[HarmonyPatch(typeof(PawnTable), nameof(PawnTable.PawnTableOnGUI))]
public static class PawnTableOnGUI_DrainRemovals_Patch
{
    static void Postfix(PawnTable __instance)
    {
        if (__instance is not PawnTable_Prisoners)
        {
            return;
        }

        List<string> pending = PawnColumnWorker_HeaderClicked_Patch.PendingColumnRemovals;
        if (pending.Count == 0)
        {
            return;
        }

        PrisonerManagementPanelSettings settings = PrisonerManagementPanelMod.Settings;
        if (settings == null)
        {
            pending.Clear();
            return;
        }

        foreach (string defName in pending)
        {
            settings.SetColumnVisible(defName, false);
        }

        pending.Clear();

        MainTabWindow_PrisonersTab window = Find.WindowStack.Windows
            .OfType<MainTabWindow_PrisonersTab>()
            .FirstOrDefault();
        window?.Notify_PawnsChanged();
    }
}

[HarmonyPatch(typeof(PawnColumnWorker), "GetHeaderTip")]
public static class PawnColumnWorker_HeaderTip_Patch
{
    static void Postfix(PawnColumnWorker __instance, PawnTable table, ref string __result)
    {
        if (table is not PawnTable_Prisoners)
        {
            return;
        }

        PawnColumnDef def = __instance.def;
        if (!PrisonerManagementPanelSettings.IsManageableColumn(def))
        {
            return;
        }

        string hint = "PrisonerColumns_DragHint".Translate();
        if (def.defName != PrisonerManagementPanelSettings.LabelColumnDefName)
        {
            hint += "\n" + "PrisonerColumns_RightClickRemoveHint".Translate();
        }

        __result = __result.NullOrEmpty() ? hint : __result + "\n\n" + hint;
    }
}
