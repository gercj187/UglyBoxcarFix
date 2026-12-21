//FILE:		Patches.cs

using System;
using HarmonyLib;

namespace UglyBoxcarFix
{
	// CarSpawner.Awake legt den Wagen-Pool an (instanziert die Prefabs) → vorher die Prefabs anpassen.
	// Läuft bei jedem Laden der Welt, bereits angepasste Prefabs werden übersprungen.
	[HarmonyPatch(typeof(CarSpawner), "Awake")]
	internal static class CarSpawnerAwakePatch
	{
		[HarmonyPrefix]
		private static void Prefix()
		{
			try
			{
				BogieShifter.ApplyAll();
				EuroBogiesCompat.TryRegister("world load");	// falls EuroBogies beim Start noch nicht geladen war
			}
			catch (Exception e)
			{
				ModLog.Error("Adjusting bogies failed: " + e);
			}
		}
	}
}
