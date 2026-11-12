using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace NOTargetArrowFix
{
    internal static class Patches
    {
        // The dead-astern side memory belongs to one marker: the target arrow
        // keeps its side, while the airbase markers (same function, no marker
        // context) each just take the nearer side.
        private class SideMemory { public int Side = EdgePin.NoSide; }
        private static readonly ConditionalWeakTable<HUDUnitMarker, SideMemory> sides =
            new ConditionalWeakTable<HUDUnitMarker, SideMemory>();
        [ThreadStatic] private static HUDUnitMarker currentMarker;
        private static bool failureLogged;

        [HarmonyPrefix, HarmonyPatch(typeof(HUDUnitMarker), nameof(HUDUnitMarker.UpdatePosition))]
        private static void MarkerEnter(HUDUnitMarker __instance) => currentMarker = __instance;

        [HarmonyFinalizer, HarmonyPatch(typeof(HUDUnitMarker), nameof(HUDUnitMarker.UpdatePosition))]
        private static Exception MarkerLeave(Exception __exception)
        {
            currentMarker = null;
            return __exception;
        }

        // Replaces the game's version; same contract: returns true when the point
        // is off screen, rayToScreen = screen position (pinned to the edge if so),
        // arrowAngle = direction in radians (0 = right, counter-clockwise).
        [HarmonyPrefix, HarmonyPatch(typeof(HUDFunctions), nameof(HUDFunctions.PinToScreenEdge))]
        private static bool PinToScreenEdge(Vector3 coords, ref Vector3 rayToScreen, ref float arrowAngle, ref bool __result)
        {
            if (!Plugin.Enabled.Value) return true;
            try
            {
                Camera cam = SceneSingleton<CameraStateManager>.i.mainCamera;
                // View space looks down -z (OpenGL convention); flip to z = forward.
                Vector3 local = cam.worldToCameraMatrix.MultiplyPoint3x4(coords);
                local.z = -local.z;
                Matrix4x4 proj = cam.projectionMatrix;
                float w = Screen.width, h = Screen.height;

                SideMemory memory = currentMarker != null ? sides.GetOrCreateValue(currentMarker) : null;
                int side = memory?.Side ?? EdgePin.NoSide;
                PinResult r = EdgePin.Pin(local.x, local.y, local.z, proj.m00 * w / 2, proj.m11 * h / 2, w, h,
                                          Plugin.AsternDeg.Value, Plugin.HysteresisDeg.Value, ref side);
                if (memory != null) memory.Side = side;

                if (r.Pinned)
                {
                    rayToScreen = new Vector3(r.X, r.Y, 0f);
                }
                else
                {
                    // On screen: exactly the game's own position.
                    Vector3 s = cam.WorldToScreenPoint(coords);
                    rayToScreen = new Vector3(s.x, s.y, 0f);
                }
                arrowAngle = r.AngleRad;
                __result = r.Pinned;
                return false;
            }
            catch (Exception e)
            {
                if (!failureLogged)
                {
                    failureLogged = true;
                    Plugin.Log.LogError($"Arrow fix failed, using the game's version: {e}");
                }
                return true;
            }
        }
    }
}
