//FILE:		Settings.cs

using UnityModManagerNet;

namespace UglyBoxcarFix
{
	// =========================
	// EINSTELLUNGEN
	// =========================
	// Der Versatz selbst ist bewusst KEINE Einstellung: er wird beim Laden der Welt fest ins Prefab geschrieben,
	// noch bevor im Multiplayer Einstellungen des Hosts ankommen könnten. Ein fester Wert ist auf allen Rechnern
	// gleich – es gibt also nichts, was der Host vorgeben müsste. Nur Debug-Optionen (lokal).
	public class Settings : UnityModManager.ModSettings
	{
		/// <summary>Debug-Hauptschalter (unten rechts) – blendet die Debug-Optionen ein.</summary>
		public bool showDebug = false;

		/// <summary>Ausführliche Meldungen (ab Installation an).</summary>
		public bool debugLogs = true;

		/// <summary>Zusätzlich eigene Logdatei UglyBoxcarFix.log (ab Installation an).</summary>
		public bool ownLogFile = true;

		public override void Save(UnityModManager.ModEntry modEntry) => Save(this, modEntry);
	}
}
