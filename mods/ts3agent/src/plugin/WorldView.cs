using System;
using System.Collections.Generic;

namespace Ts3Agent
{
    // Game-independent part of camera {world: true} (tools/selftest/worldview checks it): the camera target for a high view over
    // the town that does not page lots in. ts3fixes' clouded must-load treats a lot as near the camera when the 2-D distance
    // from the camera target (or eye) to the lot rectangle is under kCldFarM = 250 m (CloudedCensus.CldDist, CloudedHouseholdCore
    // .CameraNear; height is ignored), so the target goes to the emptiest spot of the lot area: the point with at least
    // `need` m to every lot centre (lot half-size pad + 250 + the eye's back offset), closest to the centre of the lots; when no
    // point is that clear, the clearest one (the caller reports clear_m so a human sees it).
    // shortcut: lot centres plus a fixed 64 m half-size pad stand in for the lot rectangles (CldDist's own fallback); a lot
    // bigger than that can still page in at the edge. Upgrade to Lot.Corners if a run shows a page-in from the hold window.
    public static class WorldView
    {
        public const float NearM = 250f, LotPadM = 64f;

        // xs/zs: lot centres. Returns target x/z and the clearance (m, centre distance minus pad) of that spot.
        public static void Pick(float[] xs, float[] zs, float back, out float tx, out float tz, out float clearM)
        {
            tx = 0; tz = 0; clearM = 0;
            int n = xs.Length;
            if (n == 0) return;
            float minX = xs[0], maxX = xs[0], minZ = zs[0], maxZ = zs[0], cx = 0, cz = 0;
            for (int i = 0; i < n; i++)
            {
                minX = Math.Min(minX, xs[i]); maxX = Math.Max(maxX, xs[i]); minZ = Math.Min(minZ, zs[i]); maxZ = Math.Max(maxZ, zs[i]);
                cx += xs[i] / n; cz += zs[i] / n;
            }
            float need = NearM + back + 20f;
            bool haveOk = false; float bestClear = float.MinValue, bestD = float.MaxValue;
            const int G = 48;
            for (int gx = 0; gx <= G; gx++)
                for (int gz = 0; gz <= G; gz++)
                {
                    float px = minX + (maxX - minX) * gx / G, pz = minZ + (maxZ - minZ) * gz / G;
                    float clear = float.MaxValue;
                    for (int i = 0; i < n; i++)
                    {
                        float dx = xs[i] - px, dz = zs[i] - pz;
                        clear = Math.Min(clear, (float)Math.Sqrt(dx * dx + dz * dz) - LotPadM);
                    }
                    float d = (px - cx) * (px - cx) + (pz - cz) * (pz - cz);
                    bool ok = clear >= need;
                    if (ok ? (!haveOk || d < bestD) : (!haveOk && clear > bestClear))
                    {
                        haveOk |= ok; bestClear = clear; bestD = d; tx = px; tz = pz; clearM = clear;
                    }
                }
        }
    }
}
