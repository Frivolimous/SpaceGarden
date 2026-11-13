using Godot;

namespace SpaceGarden;

// Dev aid: "-- --screenshot=out.png [--frames=N]" saves the viewport after N physics ticks (1/60 s) and quits;
// "--at=60,600,1800" saves out_60.png, out_600.png, ... instead. The PNG keeps the window's transparency
// (add --backdrop=101820 to see the plant against a colour). "--prune=N" prunes the biggest branch off the core's
// first stem at tick N, to catch the cut branch drifting off; "--undo=N" undoes it at tick N; "--shaping=N" places one
// of each shaping tool at tick N (see Main.PlaceShaping). "--resize=N,1.25" sets the plant's size at tick N, and
// "--retext=N,130" the Text size at tick N, as the Settings menu does (the live restyle; --textsize starts at one).
public static class Screenshot
{
    public static async void CaptureIfRequested(Node owner)
    {
        string? path = null;
        int? pruneAt = null, undoAt = null, shapingAt = null;
        (int At, float Size)? resize = null, retext = null;
        var frames = new List<int> { 60 };
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--screenshot=")) path = arg["--screenshot=".Length..];
            else if (arg.StartsWith("--frames=")) frames = new List<int> { int.Parse(arg["--frames=".Length..]) };
            else if (arg.StartsWith("--at=")) frames = arg["--at=".Length..].Split(',').Select(int.Parse).ToList();
            else if (arg.StartsWith("--prune=")) pruneAt = int.Parse(arg["--prune=".Length..]);
            else if (arg.StartsWith("--undo=")) undoAt = int.Parse(arg["--undo=".Length..]);
            else if (arg.StartsWith("--shaping=")) shapingAt = int.Parse(arg["--shaping=".Length..]);
            else if (arg.StartsWith("--resize=") && arg["--resize=".Length..].Split(',') is [var at, var size])
                resize = (int.Parse(at), float.Parse(size, System.Globalization.CultureInfo.InvariantCulture));
            else if (arg.StartsWith("--retext=") && arg["--retext=".Length..].Split(',') is [var tick, var percent])
                retext = (int.Parse(tick), float.Parse(percent, System.Globalization.CultureInfo.InvariantCulture) / 100);
        }
        if (path == null) return;

        var tree = owner.GetTree();
        int frame = 0;
        foreach (var target in frames.Order())
        {
            while (frame < target)
            {
                await owner.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
                frame++;
                if (frame == pruneAt && owner is Main main) PruneBiggest(main.Garden);
                if (frame == undoAt && owner is Main m && m.Garden.UndoPrune() is { } back) m.View.Restored(back);
                if (frame == shapingAt && owner is Main shaped) shaped.PlaceShaping();
                if (frame == resize?.At && owner is Main sized) sized.Widget.PlantScale = resize.Value.Size;
                if (frame == retext?.At && owner is Main texted) texted.Widget.TextScale = retext.Value.Size;
            }
            await owner.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var file = frames.Count == 1 ? path : path.Replace(".png", $"_{target}.png");
            owner.GetViewport().GetTexture().GetImage().SavePng(file);
            GD.Print($"Screenshot saved: {file}");
        }
        tree.Quit();
    }

    static void PruneBiggest(Garden garden)
    {
        int Size(PlantNode n) => 1 + n.Branches.Sum(Size) + n.Fruits.Count;
        var stem = garden.Core.Branches.FirstOrDefault();
        if (stem?.Branches.MaxBy(Size) is { } branch) garden.Prune(branch);
    }
}
