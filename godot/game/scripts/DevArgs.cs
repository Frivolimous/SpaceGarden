using Godot;

namespace SpaceGarden;

// The command line's dev options (everything after "--": --grow, --fresh, --profile, --screenshot and the rest; see
// godot/README.md, Dev options). Debug builds only: a release export (the beta) ignores them all, so a tester's
// shortcut or a stray argument can't speed the garden up, swap its save or quit it after a screenshot.
public static class DevArgs
{
    public static string[] All => OS.IsDebugBuild() ? OS.GetCmdlineUserArgs() : [];
}
