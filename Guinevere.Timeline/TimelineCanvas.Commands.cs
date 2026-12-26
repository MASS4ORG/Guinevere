using JetBrains.Annotations;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Provides reversible clip commands for timeline views.</summary>
public sealed partial class TimelineCanvas
{
    TimelineClipboard? _clipboard;

    /// <summary>Copies selected clips and their track destinations without changing edit history.</summary>
    [PublicAPI]
    public bool CopySelection()
    {
        if (!PrepareSelection() || History is not { } history)
        {
            return false;
        }

        return TryCommand(() => _clipboard = TimelineClipboard.Copy(history.Document, Selection));
    }

    /// <summary>Copies and removes selected clips in one undoable edit.</summary>
    [PublicAPI]
    public bool CutSelection()
    {
        if (!PrepareSelection() || History is not { } history)
        {
            return false;
        }

        return TryCommand(() =>
        {
            var clipboard = TimelineClipboard.Copy(history.Document, Selection);
            history.Execute(document => TimelineEdits.Delete(document, Selection));
            _clipboard = clipboard;
            Selection.Clear();
        });
    }

    /// <summary>Pastes clipboard clips at the playhead on their captured tracks and selects the copies.</summary>
    [PublicAPI]
    public bool PasteSelection()
    {
        if (History is not { } history || _clipboard is not { Clips.IsEmpty: false } clipboard)
        {
            return false;
        }

        var previousIds = AllClips(history.Document.Tracks).Select(static clip => clip.Id).ToHashSet();
        if (!TryEdit(document => clipboard.Paste(document, PlayheadTime - clipboard.Origin)))
        {
            return false;
        }

        Selection.Clear();
        Selection.UnionWith(AllClips(history.Document.Tracks).Select(static clip => clip.Id)
            .Where(id => !previousIds.Contains(id)));
        SynchronizeSelection(history.Document);
        return true;
    }

    /// <summary>Duplicates selected clips immediately after their combined range in one undoable edit.</summary>
    [PublicAPI]
    public bool DuplicateSelection()
    {
        if (!PrepareSelection() || History is not { } history)
        {
            return false;
        }

        return TryCommand(() =>
        {
            var clipboard = TimelineClipboard.Copy(history.Document, Selection);
            var delta = clipboard.Clips.Max(static clip => clip.Range.End) - clipboard.Origin;
            var before = AllClips(history.Document.Tracks).Select(static clip => clip.Id).ToHashSet();
            history.Execute(document => clipboard.Paste(document, delta));
            Selection.Clear();
            Selection.UnionWith(AllClips(history.Document.Tracks).Select(static clip => clip.Id)
                .Where(id => !before.Contains(id)));
            SynchronizeSelection(history.Document);
        });
    }

    /// <summary>Splits all selected clips at the playhead or rejects the whole edit.</summary>
    [PublicAPI]
    public bool SplitSelection() => PrepareSelection() && TryEdit(document =>
        TimelineEdits.Split(document, Selection, PlayheadTime));

    bool PrepareSelection()
    {
        if (History is not { } history)
        {
            return false;
        }

        SynchronizeSelection(history.Document, true);
        return Selection.Count > 0;
    }

    void SynchronizeSelection(TimelineDocument document, bool force = false)
    {
        if (!force && ReferenceEquals(_selectionDocument, document))
        {
            return;
        }

        _selectionDocument = document;
        Selection.IntersectWith(AllClips(document.Tracks).Select(static clip => clip.Id));
        if (!document.Markers.Any(marker => marker.Id == _selectedMarker))
        {
            _selectedMarker = null;
        }
        if (!document.Regions.Any(region => region.Id == _selectedRegion))
        {
            _selectedRegion = null;
        }
    }

    bool HandleClipCommand(KeyboardKey key)
    {
        switch (key)
        {
            case KeyboardKey.C: CopySelection(); break;
            case KeyboardKey.X: CutSelection(); break;
            case KeyboardKey.V: PasteSelection(); break;
            case KeyboardKey.D: DuplicateSelection(); break;
            case KeyboardKey.B: SplitSelection(); break;
            case KeyboardKey.A when History is { } history:
                Selection.Clear();
                Selection.UnionWith(AllClips(history.Document.Tracks).Select(static clip => clip.Id));
                break;
            default: return false;
        }

        return true;
    }

    bool HandleCanvasKey(Gui gui, KeyboardKey key)
    {
        var control = gui.Input.IsKeyDown(KeyboardKey.LeftControl) || gui.Input.IsKeyDown(KeyboardKey.RightControl);
        if (control && HandleHistoryCommand(key))
        {
            return true;
        }
        if (control && HandleClipCommand(key))
        {
            return true;
        }

        return HandleEditKey(key) || HandleTransportKey(key);
    }

    bool HandleEditKey(KeyboardKey key) => HandleRegionKey(key) || HandleDeleteKey(key) || HandleFrameKey(key);

    bool HandleHistoryCommand(KeyboardKey key)
    {
        if (key is not (KeyboardKey.Z or KeyboardKey.Y))
        {
            return false;
        }
        if (History is { } history)
        {
            if (key == KeyboardKey.Z) { history.Undo(); }
            else { history.Redo(); }
            SynchronizeSelection(history.Document);
        }

        return true;
    }

    bool HandleDeleteKey(KeyboardKey key)
    {
        if (key is not (KeyboardKey.Delete or KeyboardKey.Backspace) || Selection.Count == 0 || History is null)
        {
            return false;
        }

        var ids = Selection.ToArray();
        if (TryEdit(document => TimelineEdits.Delete(document, ids)))
        {
            Selection.Clear();
        }

        return true;
    }

    bool HandleFrameKey(KeyboardKey key)
    {
        if (key != KeyboardKey.F || History is not { } history)
        {
            return false;
        }

        Fit(history.Document);
        return true;
    }

    bool TryCommand(Action command)
    {
        try
        {
            command();
            EditError = null;
            return true;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or OverflowException)
        {
            EditError = error.Message;
            EditRejected?.Invoke(error.Message);
            return false;
        }
    }
}
