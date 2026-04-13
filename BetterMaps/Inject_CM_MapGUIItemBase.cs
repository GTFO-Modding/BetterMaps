using CellMenu;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace BetterMaps;
[HarmonyPatch(typeof(CM_MapGUIItemBase), nameof(CM_MapGUIItemBase.PlaceInGUI))]
internal static class Inject_CM_MapGUIItemBase
{
    [HarmonyPatch(new Type[] { typeof(Vector3), typeof(Vector3), typeof(Vector3), typeof(bool) })]
    static void Prefix(ref bool adjustUpSideDown)
    {
        adjustUpSideDown = true;
    }
}
