//FILE:		EuroBogiesCompat.cs

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DV.ThingTypes;
using DV.ThingTypes.TransitionHelpers;
using UnityEngine;
using UnityModManagerNet;

namespace UglyBoxcarFix
{
	// =========================
	// EUROBOGIES-KOMPATIBILITÄT (nur wenn DVCarChanger + EuroBogies aktiv sind)
	// =========================
	// EuroBogies (B0SS, Wiz) bringt für alle Güterwagen außer Boxcar, Militär-Boxcar und Kühlwagen europäische
	// Drehgestelle mit – bei den drei Wagen stand das Drehgestell zu weit außen. Mit dem Versatz dieser Mod passt es,
	// darum legen wir für die drei Wagen eigene CarChanger-Modifikationen an:
	//   • Vorlage = die EuroBogies-Modifikationen der Gondola (U25 grau / U25 braun)
	//   • geklont (ScriptableObject), nur ID und Wagentyp geändert → gleiche Drehgestell-Prefabs, gleicher Radradius,
	//     gleicher Anzeigename ("U25 Bogie (Grey)" …)
	//   • bei CarChanger über ChangeManager.AddToCarType angemeldet (wie beim Laden eines Packs)
	// CarChanger setzt das neue Drehgestell als Kind des Bogie-Transforms ein → es sitzt automatisch an der
	// versetzten Position. Ohne EuroBogies passiert hier nichts.
	//
	// Keine Verweise auf CarChanger-Typen im Code (nur Reflection, einmal aufgelöst) → die Mod lädt auch ohne CarChanger.
	internal static class EuroBogiesCompat
	{
		private const string CarChangerModId = "DVCarChanger";
		private const string EuroBogiesModId = "EuroBogies";
		private const string GameAssembly = "CarChanger.Game";
		private const string ChangeManagerType = "CarChanger.Game.ChangeManager";

		// Vorlagen aus EuroBogies → Namensteil der neuen Modifikation
		private static readonly (string sourceId, string suffix)[] Sources =
		{
			("U25_GondolaGrey", "Grey"),
			("U25_GondolaBrown", "Brown"),
		};

		// unsere drei Wagen → Namensteil der neuen Modifikation (WagonType-Werte von CarChanger = TrainCarType-Werte)
		private static readonly (TrainCarType type, string name)[] Targets =
		{
			(TrainCarType.BoxcarBrown, "Boxcar"),
			(TrainCarType.BoxcarMilitary, "BoxcarMilitary"),
			(TrainCarType.RefrigeratorWhite, "Refrigerator"),
		};

		private const string IdPrefix = "U25_";

		private static bool finished;
		private static bool waitLogged;

		/// <summary>Modifikationen sind bei CarChanger angemeldet.</summary>
		public static bool Active { get; private set; }

		/// <summary>
		/// Nach dem Laden aller Mods und nochmals beim Laden der Welt aufrufen.
		/// Meldet die Modifikationen genau einmal an.
		/// </summary>
		public static void TryRegister(string when)
		{
			if (finished)
				return;

			if (!ModActive(CarChangerModId) || !ModActive(EuroBogiesModId))
			{
				finished = true;
				ModLog.Debug("EuroBogies not installed – compatibility off.");
				return;
			}

			try
			{
				Register(when);
			}
			catch (Exception e)
			{
				finished = true;
				ModLog.Warn("EuroBogies compatibility failed: " + (e.InnerException ?? e).Message);
			}
		}

		private static void Register(string when)
		{
			// --- CarChanger per Reflection (einmalig) ---
			var asm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == GameAssembly);
			var manager = asm?.GetType(ChangeManagerType);
			var loadedField = manager?.GetField("LoadedConfigs", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
			var addToType = manager?.GetMethod("AddToCarType", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
			if (loadedField == null || addToType == null)
			{
				finished = true;
				ModLog.Warn("EuroBogies: CarChanger API not found (ChangeManager.LoadedConfigs / AddToCarType) – other CarChanger version?");
				return;
			}

			if (loadedField.GetValue(null) is not IDictionary loaded)
			{
				finished = true;
				ModLog.Warn("EuroBogies: CarChanger LoadedConfigs unreadable.");
				return;
			}

			// --- Vorlagen suchen (alle geladenen Modifikationen, egal welcher Lackierung) ---
			var sources = new Dictionary<string, ScriptableObject>();
			foreach (var list in loaded.Values)
			{
				if (list is not IEnumerable configs)
					continue;
				foreach (var cfg in configs)
				{
					if (cfg is ScriptableObject so && GetId(so) is string id && !sources.ContainsKey(id))
						sources[id] = so;
				}
			}

			var found = Sources.Where(s => sources.ContainsKey(s.sourceId)).ToList();
			if (found.Count == 0)
			{
				// EuroBogies-Pack noch nicht geladen → beim Laden der Welt nochmal
				if (!waitLogged)
				{
					waitLogged = true;
					ModLog.Debug($"EuroBogies: templates not loaded yet ({when}) – retry later.");
				}
				return;
			}

			finished = true;
			int added = 0;

			foreach (var target in Targets)
			{
				TrainCarLivery? livery = null;
				try { livery = target.type.ToV2(); } catch { }
				var parent = livery?.parentType;
				if (parent == null)
				{
					ModLog.Warn($"EuroBogies: car type {target.type} not found.");
					continue;
				}

				// bringt EuroBogies selbst schon etwas für diesen Wagen mit → nichts doppelt anlegen
				if (HasEuroConfig(loaded, parent))
				{
					ModLog.Info($"EuroBogies: {target.name} already has EuroBogies configs – skipped.");
					continue;
				}

				foreach (var src in found)
				{
					var template = sources[src.sourceId];
					var clone = UnityEngine.Object.Instantiate(template);
					string newId = IdPrefix + target.name + src.suffix;
					clone.name = target.name + src.suffix;
					clone.hideFlags = HideFlags.DontUnloadUnusedAsset;

					if (!SetField(clone, "ModificationId", newId) || !SetEnumField(clone, "CarType", (int)target.type))
					{
						ModLog.Warn($"EuroBogies: could not prepare {newId} – skipped.");
						UnityEngine.Object.Destroy(clone);
						continue;
					}

					addToType.Invoke(null, new object[] { parent, clone });
					added++;
					ModLog.Debug($"EuroBogies: added {newId} (template {src.sourceId}) for {parent.id}");
				}
			}

			Active = added > 0;
			ModLog.Info($"EuroBogies compatibility: {added} bogie option(s) added for boxcars/refrigerator ({when}).");
		}

		// =========================
		// HELFER
		// =========================
		private static bool ModActive(string id)
		{
			var m = UnityModManager.FindMod(id);
			return m != null && m.Active;
		}

		private static string? GetId(object cfg)
		{
			return cfg.GetType().GetField("ModificationId", BindingFlags.Public | BindingFlags.Instance)?.GetValue(cfg) as string;
		}

		private static bool HasEuroConfig(IDictionary loaded, TrainCarType_v2 parent)
		{
			foreach (var l in parent.liveries)
			{
				if (l == null || !loaded.Contains(l) || loaded[l] is not IEnumerable configs)
					continue;
				foreach (var cfg in configs)
					if (cfg != null && GetId(cfg) is string id && id.StartsWith(IdPrefix, StringComparison.Ordinal))
						return true;
			}
			return false;
		}

		private static bool SetField(object obj, string name, object value)
		{
			var f = obj.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance);
			if (f == null)
				return false;
			f.SetValue(obj, value);
			return true;
		}

		private static bool SetEnumField(object obj, string name, int value)
		{
			var f = obj.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance);
			if (f == null || !f.FieldType.IsEnum)
				return false;
			f.SetValue(obj, Enum.ToObject(f.FieldType, value));
			return true;
		}
	}
}
