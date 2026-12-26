using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Provides timeline canvas region behavior.</summary>
public sealed partial class TimelineCanvas
{
    Guid? _selectedMarker;
    Guid? _selectedRegion;
    TimelineMarker? _dragMarker;
    TimelineTime _markerPreview;

    /// <summary>Gets the selected marker identity, if any.</summary>
    public Guid? SelectedMarker => _selectedMarker;
    /// <summary>Gets the selected region identity, if any.</summary>
    public Guid? SelectedRegion => _selectedRegion;

    void DrawRegions(Gui gui, LayoutNode canvas, TimelineDocument document)
    {
        DrawRegionBands(gui, canvas, document);
        DrawMarkers(gui, canvas, document);
    }

    void DrawRegionBands(Gui gui, LayoutNode canvas, TimelineDocument document)
    {
        foreach (var region in document.Regions)
        {
            var left = Math.Max(HeaderWidth,
                HeaderWidth + (region.Range.Start.TotalSeconds - _frameStart) * _frameScale);
            var right = Math.Min(_frameWidth,
                HeaderWidth + (region.Range.End.TotalSeconds - _frameStart) * _frameScale);
            if (right < left)
            {
                continue;
            }

            using var key = gui.ItemKey(region.Id);
            var node = gui.StyledNode("timeline-clip", modifiers: _selectedRegion == region.Id ? ["selected"] : [])
                .Width((float)Math.Max(1, right - left)).Height(12).Absolute((float)left, 16);
            node.On<PointerDownEvent>(e =>
            {
                if (e.Button != MouseButton.Left)
                {
                    return;
                }

                _selectedRegion = region.Id;
                _selectedMarker = null;
                Selection.Clear();
                gui.Focus.RequestFocus(canvas.Id, FocusReason.Mouse);
                e.StopPropagation();
            });
            using var scope = node.Enter();
            gui.SetClipped(true);
            gui.DrawText(region.Name).HitTestVisible(false);
        }
    }

    void DrawMarkers(Gui gui, LayoutNode canvas, TimelineDocument document)
    {
        foreach (var marker in document.Markers)
        {
            var time = (_dragMarker?.Id == marker.Id ? _markerPreview : marker.Time).TotalSeconds;
            var x = HeaderWidth + (time - _frameStart) * _frameScale;
            if ((x < HeaderWidth || x > _frameWidth) && _dragMarker?.Id != marker.Id)
            {
                continue;
            }

            using var key = gui.ItemKey(marker.Id);
            var node = gui.StyledNode("timeline-marker", modifiers: _selectedMarker == marker.Id ? ["selected"] : [])
                .Width(14).Height(18).Absolute((float)x - 7, 0).Cursor(PointerCursor.Hand);
            AttachMarkerInput(gui, canvas, node, marker);
            using var scope = node.Enter();
            gui.DrawText("◆").HitTestVisible(false);
        }
    }

    void AttachMarkerInput(Gui gui, LayoutNode canvas, LayoutNode node, TimelineMarker marker)
    {
        node.On<PointerDownEvent>(e =>
        {
            if (e.Button != MouseButton.Left)
            {
                return;
            }

            _selectedMarker = marker.Id;
            _selectedRegion = null;
            Selection.Clear();
            gui.Focus.RequestFocus(canvas.Id, FocusReason.Mouse);
            e.StopPropagation();
        });
        node.On<DragStartEvent>(e =>
        {
            if (e.Button != MouseButton.Left || History is null)
            {
                return;
            }

            _dragMarker = marker;
            UpdateMarkerDrag(gui, canvas, e);
            e.StopPropagation();
        });
        node.On<DragMoveEvent>(e =>
        {
            if (e.Button != MouseButton.Left || _dragMarker?.Id != marker.Id)
            {
                return;
            }

            UpdateMarkerDrag(gui, canvas, e);
            e.StopPropagation();
        });
        node.On<DragEndEvent>(e =>
        {
            if (e.Button != MouseButton.Left || _dragMarker?.Id != marker.Id)
            {
                return;
            }

            UpdateMarkerDrag(gui, canvas, e);
            _dragMarker = null;
            if (_markerPreview != marker.Time)
            {
                var target = _markerPreview;
                TryEdit(d => TimelineEdits.MoveMarker(d, marker.Id, target));
            }
            e.StopPropagation();
        });
    }

    void UpdateMarkerDrag(Gui gui, LayoutNode canvas, DragEvent e)
    {
        var delta = (canvas.ScreenToLocal(e.Position).X - canvas.ScreenToLocal(e.Origin).X) / _frameScale;
        _markerPreview = Viewport.Place(_dragMarker!.Time + TimelineTime.FromSeconds(delta));
        gui.RequestFrame();
    }

    bool HandleRegionKey(KeyboardKey key)
    {
        if (History is not { } history)
        {
            return false;
        }

        var marker = history.Document.Markers.FirstOrDefault(item => item.Id == _selectedMarker);
        var region = history.Document.Regions.FirstOrDefault(item => item.Id == _selectedRegion);
        if (marker is null && region is null)
        {
            return false;
        }

        if (key is KeyboardKey.Delete or KeyboardKey.Backspace)
        {
            DeleteTimelineItem(marker, region);
            return true;
        }
        if (key is not (KeyboardKey.Left or KeyboardKey.Right) || FrameRate.Numerator <= 0 ||
            FrameRate.Denominator <= 0)
        {
            return false;
        }

        var step = FrameRate.AtFrame(key == KeyboardKey.Left ? -1 : 1);
        MoveTimelineItem(marker, region, step);
        return true;
    }

    void DeleteTimelineItem(TimelineMarker? marker, TimelineRegion? region)
    {
        if (marker is not null && TryEdit(d => TimelineRegionEdits.DeleteMarker(d, marker.Id)))
        {
            _selectedMarker = null;
        }
        else if (region is not null && TryEdit(d => TimelineRegionEdits.DeleteRegion(d, region.Id)))
        {
            _selectedRegion = null;
        }
    }

    void MoveTimelineItem(TimelineMarker? marker, TimelineRegion? region, TimelineTime step)
    {
        if (marker is not null)
        {
            TryEdit(d => TimelineEdits.MoveMarker(d, marker.Id, Viewport.Place(marker.Time + step)));
        }
        else if (region is not null)
        {
            TryEdit(d => TimelineRegionEdits.UpdateRegion(d, region with
            {
                Range = new TimelineRange(Viewport.Place(region.Range.Start + step),
                    Viewport.Quantize(region.Range.Duration))
            }));
        }
    }
}
