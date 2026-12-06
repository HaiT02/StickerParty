namespace StickerParty.Domain.Compositions;

/// <summary>Pen strokes added to and taken from one drawing layer.</summary>
/// <param name="ItemId">The drawing layer.</param>
/// <param name="Add">New strokes, in the order they were drawn.</param>
/// <param name="Remove">Ids of strokes that were undone or rubbed out of the list.</param>
public sealed record StrokeChange(string ItemId, IReadOnlyList<Stroke>? Add, IReadOnlyList<string>? Remove);

/// <summary>
/// A change to a picture that several people may be editing at once. It names only what one person
/// changed, so the changes of others made at the same time are kept:
/// <list type="bullet">
/// <item>stickers, text and new drawing layers are replaced or added whole (the last change wins),</item>
/// <item>pen strokes are added and removed one by one, so two people can draw on one layer,</item>
/// <item>the order only moves the items the sender knows about, others stay in their place.</item>
/// </list>
/// Applying the same edit twice gives the same picture, so a browser can safely apply its own
/// unconfirmed edit again on top of a newer picture from the server.
/// </summary>
public sealed record CompositionEdit(
    IReadOnlyList<CompositionItem>? Upserts,
    IReadOnlyList<string>? Removes,
    IReadOnlyList<StrokeChange>? Strokes,
    IReadOnlyList<string>? Order)
{
    /// <summary>Most entries in each list of one edit.</summary>
    public const int MaxEntries = 80;

    public bool IsEmpty =>
        (Upserts?.Count ?? 0) == 0 && (Removes?.Count ?? 0) == 0 && (Strokes?.Count ?? 0) == 0 && (Order?.Count ?? 0) == 0;

    /// <summary>The picture with this edit applied. The result still has to be sanitised and checked.</summary>
    public Composition ApplyTo(Composition current)
    {
        ArgumentNullException.ThrowIfNull(current);
        if ((Upserts?.Count ?? 0) > MaxEntries || (Removes?.Count ?? 0) > MaxEntries ||
            (Strokes?.Count ?? 0) > MaxEntries || (Order?.Count ?? 0) > MaxEntries)
        {
            throw new GameRuleException(ErrorCodes.InvalidComposition, "That change is too big.");
        }

        var items = current.Items.ToList();

        if (Removes is { Count: > 0 } removes)
        {
            var gone = removes.ToHashSet(StringComparer.Ordinal);
            items.RemoveAll(i => gone.Contains(i.Id));
        }

        foreach (var upsert in Upserts ?? [])
        {
            var index = items.FindIndex(i => i.Id == upsert.Id);
            if (index < 0)
            {
                items.Add(upsert);
            }
            else if (upsert.Kind == CompositionItemKind.Drawing && items[index].Kind == CompositionItemKind.Drawing)
            {
                // Two people started the same layer: keep both people's strokes.
                items[index] = upsert with { Strokes = Union(items[index].Strokes, upsert.Strokes) };
            }
            else
            {
                items[index] = upsert;
            }
        }

        foreach (var change in Strokes ?? [])
        {
            var index = items.FindIndex(i => i.Id == change.ItemId);
            var layer = index >= 0 && items[index].Kind == CompositionItemKind.Drawing
                ? items[index]
                : null;
            if (index >= 0 && layer is null)
            {
                continue; // the id now belongs to a sticker or text: nothing to draw on
            }

            var removed = (change.Remove ?? []).ToHashSet(StringComparer.Ordinal);
            var kept = (layer?.Strokes ?? []).Where(s => s.Id is null || !removed.Contains(s.Id));
            var strokes = Union(kept.ToList(), change.Add);
            if (layer is null)
            {
                // Someone else removed the layer while this person drew on it: the new lines come back.
                if (strokes.Count > 0)
                {
                    items.Add(new CompositionItem { Id = change.ItemId, Kind = CompositionItemKind.Drawing, Strokes = strokes });
                }
            }
            else
            {
                items[index] = layer with { Strokes = strokes };
            }
        }

        // A layer whose strokes were all undone is gone.
        items.RemoveAll(i => i.Kind == CompositionItemKind.Drawing && (i.Strokes?.Count ?? 0) == 0);

        if (Order is { Count: > 0 } order)
        {
            items = Reorder(items, order);
        }

        return new Composition(items);
    }

    /// <summary>The first list, then the strokes of the second that it does not have yet.</summary>
    private static List<Stroke> Union(IReadOnlyList<Stroke>? first, IReadOnlyList<Stroke>? second)
    {
        var result = (first ?? []).ToList();
        var ids = result.Where(s => s.Id is not null).Select(s => s.Id!).ToHashSet(StringComparer.Ordinal);
        foreach (var stroke in second ?? [])
        {
            if (stroke.Id is null || ids.Add(stroke.Id))
            {
                result.Add(stroke);
            }
        }

        return result;
    }

    /// <summary>
    /// Puts the items named in <paramref name="order"/> in that order, in the places those items take
    /// up now. Items the sender did not know about keep their place.
    /// </summary>
    private static List<CompositionItem> Reorder(List<CompositionItem> items, IReadOnlyList<string> order)
    {
        var byId = items.ToDictionary(i => i.Id, StringComparer.Ordinal);
        var ordered = order.Distinct(StringComparer.Ordinal).Where(byId.ContainsKey).Select(id => byId[id]).ToList();
        var named = ordered.Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
        var next = 0;
        return items.Select(i => named.Contains(i.Id) ? ordered[next++] : i).ToList();
    }
}
