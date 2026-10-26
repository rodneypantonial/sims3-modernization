// TestUfCam: docs/202 §2.1 camera queries (unseenfb.cpp UfCamMsg) on unseen-test.h's fake camera and frustum (on screen = |x| < 10).
static void TestUfCam() {
    const UnFrustumFn frSave = g_unFrustum;
    const UnInFrustumFn inSave = g_unInFrustum;
    const UnCamFn cpSave = g_unCamPos, ctSave = g_unCamTgt;
    g_unFrustum = UnFakeFrustum, g_unInFrustum = UnFakeIn, g_unCamPos = UnFakeCamPos, g_unCamTgt = UnFakeCamTgt;
    auto F = [](float f) { DWORD d; memcpy(&d, &f, 4); return d; };
    auto Ask = [&](float x, float y, float z, float r) {
        GetOptionHook(0, F(x), 0x83030000, 1), GetOptionHook(0, F(y), 0x83040000, 1), GetOptionHook(0, F(z), 0x83050000, 1);
        return GetOptionHook(0, F(r), 0x83060000, 1);
    };
    // camera 30 m above its target at the origin: reach 80 m
    g_unFakeCam[0][0] = 0, g_unFakeCam[0][1] = 30, g_unFakeCam[0][2] = 0;
    g_unFakeCam[1][0] = 0, g_unFakeCam[1][1] = 0, g_unFakeCam[1][2] = 0;
    g_unCam.ok = false;
    assert(Ask(200, 0, 0, 3) == 1);       // off screen, far: unseen
    assert(Ask(5, 0, 300, 3) == 0);       // on screen (|x| < 10) though far: seen
    assert(Ask(60, 0, 0, 3) == 0);        // off screen but inside the 80 m reach: seen
    assert(Ask(80, 0, 0, 3) == 0);        // the sphere's nearest point is inside the reach: seen
    assert(Ask(200, 0, 0, 150) == 0);     // a lot's bounding circle reaching into the camera's reach: seen
    GetOptionHook(0, F(200), 0x83030000, 1);
    assert(GetOptionHook(0, F(3), 0x83060000, 1) == 0);  // centre incomplete: seen (unknown)
    assert(Ask(200, 0, 0, -1) == 0);      // bad radius: seen
    // zoomed out: camera 130 m above the target, reach 260 m >= the 240 m wide limit: everything seen
    g_unFakeCam[0][1] = 130;
    g_unCam.ok = false;
    assert(Ask(2000, 0, 0, 3) == 0);
    // no camera: seen
    g_unFakeCam[0][1] = 30;
    g_unFrustum = []() -> void* { return NULL; };
    g_unCam.ok = false;
    assert(Ask(2000, 0, 0, 3) == 0);
    g_unFrustum = frSave, g_unInFrustum = inSave, g_unCamPos = cpSave, g_unCamTgt = ctSave;
    g_unCam.ok = false;
    printf("unseen fallback camera queries (docs/202 §2.1): frustum, reach with radius, wide camera, no camera, partial query ok\n");
}
