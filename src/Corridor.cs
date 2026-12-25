namespace Bellfall;

internal enum Feature { Empty, Door, Lantern, Satchel }

internal sealed class Cell(Feature feature)
{
    public Feature Feature { get; } = feature;
    public bool Used { get; set; }
    public bool Seen { get; set; }
    public bool Available => !Used && Feature!=Feature.Empty;
}

// One physical map per undirected link for the entire expedition. The view is
// always oriented from the room we left towards the room we selected.
internal sealed class Corridor
{
    readonly Cell[] cells;
    public int Length => cells.Length-1;
    public Corridor(int length)
    {
        cells=Enumerable.Range(0,length+1).Select(i=>new Cell(
            i==0 || i==length ? Feature.Door :
            i%12==3 ? Feature.Lantern :
            i%12==9 ? Feature.Satchel : Feature.Empty)).ToArray();
    }

    public Cell At(int index,bool reverse) => cells[reverse ? Length-index : index];
}
