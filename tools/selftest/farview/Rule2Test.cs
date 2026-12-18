using Ts3Fixes;

// go-live rule 2 as built: a Sim is never made inside the view (no exception yet)
static partial class FarViewTest
{
    static void Rule2Scene()
    {
        Eq("rule 2 in view hidden: no exception yet", false, FarSceneCore.Rule2(true, true));
    }
}
