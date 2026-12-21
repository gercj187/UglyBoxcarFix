//FILE:		Mp.cs

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityModManagerNet;

namespace UglyBoxcarFix
{
	/// <summary>
	/// Wird von UglyBoxcarFix.Multiplayer.dll implementiert. Nur einfache Typen, damit diese DLL
	/// ohne MultiplayerAPI lädt.
	/// </summary>
	public interface IMultiplayerBridge
	{
		bool IsHost { get; }
		bool IsClient { get; }
	}

	// =========================
	// MULTIPLAYER (optional)
	// =========================
	// Die Anpassung steckt fest im Prefab und ist auf allen Rechnern gleich – es gibt keine Host-Einstellungen
	// und nichts zu synchronisieren. Wichtig ist nur:
	//   • SetModCompatibility(All): Host und alle Clients brauchen die Mod (sonst stimmen die Drehgestell-
	//     Positionen, die die Multiplayer-Mod überträgt, nicht zum Wagen → Zittern/Entgleisen)
	//   • der Host schickt seine Kennung (Versatz + Wagentypen), der Client vergleicht und warnt bei Abweichung
	public static class Mp
	{
		private const string MultiplayerModId = "Multiplayer";
		private const string ApiAssemblyName = "MultiplayerAPI";
		private const string IntegrationDll = "UglyBoxcarFix.Multiplayer.dll";
		private const string EntryTypeName = "UglyBoxcarFix.Multiplayer.Entry";

		private static bool tried;
		private static IMultiplayerBridge? bridge;
		private static string lastHostSignature = "";

		public static bool Available => bridge != null;

		public static bool IsHost
		{
			get
			{
				try { return bridge != null && bridge.IsHost; }
				catch { return false; }
			}
		}

		public static bool IsClient
		{
			get
			{
				try { return bridge != null && bridge.IsClient; }
				catch { return false; }
			}
		}

		/// <summary>Für die Multiplayer-DLL.</summary>
		public static string ModId => Main.Mod.Info.Id;

		/// <summary>Kennung, die der Host an die Clients schickt.</summary>
		public static string Signature => Main.Mod.Info.Version + "|" + BogieShifter.Signature + "|EB" + (EuroBogiesCompat.Active ? "1" : "0");

		// =========================
		// LADEN DER MULTIPLAYER-DLL (nur einmal versuchen)
		// =========================
		public static void Initialize(UnityModManager.ModEntry modEntry)
		{
			if (tried)
				return;
			tried = true;

			try
			{
				var multiplayer = UnityModManager.FindMod(MultiplayerModId);
				bool apiLoaded = AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == ApiAssemblyName);
				if (multiplayer == null || !multiplayer.Enabled || !apiLoaded)
				{
					ModLog.Info("Multiplayer available: False");
					return;
				}

				string path = Path.Combine(Main.Mod.Path, IntegrationDll);
				if (!File.Exists(path))
				{
					ModLog.Warn(IntegrationDll + " not found – Multiplayer available: False");
					return;
				}

				var asm = Assembly.LoadFrom(path);
				var init = asm.GetType(EntryTypeName)?.GetMethod("Init", BindingFlags.Public | BindingFlags.Static);
				if (init == null)
				{
					ModLog.Warn(EntryTypeName + ".Init not found – Multiplayer available: False");
					return;
				}

				bool ok = init.Invoke(null, null) is bool b && b;
				ModLog.Info("Multiplayer available: " + (ok && Available ? "True" : "False"));
			}
			catch (Exception e)
			{
				bridge = null;
				ModLog.Warn("Multiplayer integration failed: " + (e.InnerException ?? e).Message + " – Multiplayer available: False");
			}
		}

		/// <summary>Aus UglyBoxcarFix.Multiplayer.Entry.Init.</summary>
		public static void Register(IMultiplayerBridge impl)
		{
			bridge = impl;
		}

		/// <summary>Meldungen der Multiplayer-DLL.</summary>
		public static void Log(string msg) => ModLog.Debug("MP: " + msg);

		// =========================
		// CLIENT: Kennung des Hosts prüfen
		// =========================
		/// <summary>Aus der Multiplayer-DLL, wenn das Paket des Hosts ankommt.</summary>
		public static void OnHostSignature(string hostSignature)
		{
			if (hostSignature == lastHostSignature)
				return;
			lastHostSignature = hostSignature;

			string own = Signature;
			if (hostSignature == own)
				ModLog.Debug("MP: host uses the same bogie offset (" + own + ")");
			else
				ModLog.Warn("MP: host uses a different version/offset! host '" + hostSignature + "', own '" + own +
					"' – cars may jitter or derail. Install the same mod version on all machines.");
		}

		/// <summary>Verbindung getrennt.</summary>
		public static void OnClientStopped()
		{
			lastHostSignature = "";
		}
	}
}
