using System.Collections.Generic;

namespace Ts3Fixes
{
    // Far events lane F13b (docs/1067): alien visit, full moon zombies and lunacy, unicorn (FevKind.Alien, Sub 1), werewolf change. Stub. Switch farevnight (default off, needs farevents); counter slots 9419-9428.
    public static partial class Fixes
    {
        static void FevNightRegister(List<FevAdapter> into) { }  // Alien adapter Sub 0 = alien visit; its Hooks() also take the moon and werewolf hooks
    }
}
