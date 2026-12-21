//FILE:		Main.cs

using System.Reflection;
using HarmonyLib;
using UnityModManagerNet;

namespace UglyBoxcarFix
{
	public static class Main
	{
		public static UnityModManager.ModEntry Mod = null!;
		public static Settings Settings = null!;

		private static Harmony? harmony;

		// Kurzformen für die Loc-Vorlage und die übrige Mod
		public static void Log(string msg) => ModLog.Debug(msg);

		// =========================
		// LOAD
		// =========================
		// Kein OnUnload: die Drehgestelle werden im Prefab versetzt und lassen sich während der Sitzung
		// nicht zurücknehmen → UMM verlangt zum Ausschalten einen Neustart des Spiels.
		public static bool Load(UnityModManager.ModEntry modEntry)
		{
			Mod = modEntry;
			Settings = UnityModManager.ModSettings.Load<Settings>(modEntry) ?? new Settings();

			ModLog.Init(modEntry.Info.Id, Settings);
			ModLog.Info("Version " + modEntry.Info.Version + " loaded");

			Loc.Init(modEntry.Path);
			UiText.Build();
			Loc.LanguageChanged += UiText.Build;

			modEntry.OnGUI = SettingsGui.Draw;
			modEntry.OnSaveGUI = OnSaveGUI;
			modEntry.OnLateUpdate = InitMultiplayer;		// erst wenn alle Mods geladen sind

			// genau EIN PatchAll pro Spielsitzung
			if (harmony == null)
			{
				harmony = new Harmony(modEntry.Info.Id);
				harmony.PatchAll(Assembly.GetExecutingAssembly());
			}

			return true;
		}

		private static void OnSaveGUI(UnityModManager.ModEntry modEntry)
		{
			Settings.Save(modEntry);
		}

		private static void InitMultiplayer(UnityModManager.ModEntry modEntry, float dt)
		{
			modEntry.OnLateUpdate = null;
			Mp.Initialize(modEntry);
			EuroBogiesCompat.TryRegister("startup");		// damit die Optionen schon im CarChanger-Menü stehen
		}
	}
}
