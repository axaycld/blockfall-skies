using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>
    /// Single color source for Blockfall Skies.
    /// Style: Grounded voxel air-combat — desaturated Valmoran steel and dusk slate
    /// broken by glowing Lattice cyan and emergency core amber.
    /// </summary>
    public static class Palette
    {
        public static readonly Color SkyZenith       = Hex("#04070E");
        public static readonly Color SkyHorizon      = Hex("#09111F");
        public static readonly Color SeaBase         = Hex("#060B14");
        public static readonly Color CloudTint       = Hex("#1D283A");

        public static readonly Color HullPrimary     = Hex("#C8CCD4");
        public static readonly Color HullSecondary   = Hex("#363E4A");
        public static readonly Color CargoCamoLight  = Hex("#7D8871");
        public static readonly Color CargoCamoDark   = Hex("#495443");
        public static readonly Color PatchMismatched = Hex("#D9822B");
        public static readonly Color PatchKorrin     = Hex("#7A8B99");

        public static readonly Color KeyLight        = Hex("#B8D4FF");
        public static readonly Color AmbientSky      = Hex("#1E2C47");
        public static readonly Color AmbientEquator  = Hex("#121A2B");
        public static readonly Color AmbientGround   = Hex("#0D0B0A");

        public static readonly Color EngineGlow      = Hex("#5CE1FF");
        public static readonly Color LatticeCore     = Hex("#FF3B28");
        public static readonly Color TargetAccent    = Hex("#FFE073");

        public static readonly Color HudPanel        = Hex("#0B101B");
        public static readonly Color HudText         = Hex("#E6EDF7");
        public static readonly Color HudDanger       = Hex("#FF4D2D");

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }
    }
}
