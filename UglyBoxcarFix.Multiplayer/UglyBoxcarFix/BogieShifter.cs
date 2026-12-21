//FILE:		BogieShifter.cs

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DV.ThingTypes;
using DV.ThingTypes.TransitionHelpers;
using UnityEngine;

namespace UglyBoxcarFix
{
	// =========================
	// DREHGESTELLE IM PREFAB VERSETZEN
	// =========================
	// Warum im Prefab und vor CarSpawner.Awake:
	//   • Bogie.Awake merkt sich transform.localPosition (Rückstellung nach Entgleisung/Rerail).
	//   • Bogie.SetupPhysics legt das ConfigurableJoint an der AKTUELLEN Position an
	//     (connectedAnchor = Wagenkasten.InverseTransformPoint(Drehgestell-Position)) → Drehpunkt = neue Position.
	//   • TrainCar.SetTrack und das Aufgleisen rechnen mit den Weltpositionen der Drehgestelle.
	//   • CarSpawner.Awake füllt sofort den Wagen-Pool aus den Prefabs.
	//   → Wird das Prefab vorher geändert, baut das Spiel alles selbst richtig auf; kein Wagen wird nachträglich verbogen.
	//
	// Zusätzlich werden die Ersatz-Kollider unter [colliders]/[bogies] mitversetzt (nur bei entgleisten Wagen aktiv).
	// Kupplungen, Puffer und Bremsschläuche sitzen am Wagenkasten und bleiben, wo sie sind.
	internal static class BogieShifter
	{
		/// <summary>Versatz je Drehgestell zur Wagenmitte hin (Meter).</summary>
		public const float OffsetMeters = 0.40f;

		/// <summary>
		/// Betroffene Wagen (TrainCarType-Werte). Es werden ALLE Lackierungen des jeweiligen Wagentyps angepasst
		/// (gleiches Modell → gleiche Drehgestellposition, gemischte Züge sehen einheitlich aus).
		/// </summary>
		private static readonly TrainCarType[] Targets =
		{
			TrainCarType.BoxcarBrown,			// 400 – Gedeckter Güterwagen (alle Farben)
			TrainCarType.BoxcarMilitary,		// 404 – Gedeckter Güterwagen Militär
			TrainCarType.RefrigeratorWhite,		// 450 – Kühlwagen
		};

		private const string CollidersRootName = "[colliders]";
		private const string BogieCollidersName = "[bogies]";

		// Prefabs, die in dieser Sitzung schon versetzt wurden (Instanz-ID – würde Unity ein Prefab neu laden,
		// hätte es eine neue ID und würde wieder angepasst, aber nie doppelt).
		private static readonly HashSet<int> adjusted = new();

		/// <summary>Kennung der Anpassung – im Multiplayer zwischen Host und Client verglichen.</summary>
		public static string Signature =>
			OffsetMeters.ToString("0.000", CultureInfo.InvariantCulture) + "|" +
			string.Join(",", Targets.Select(t => ((int)t).ToString(CultureInfo.InvariantCulture)));

		// =========================
		// ALLE ZIELWAGEN
		// =========================
		/// <summary>Aus CarSpawner.Awake (Prefix) – bevor der erste Wagen entsteht.</summary>
		public static void ApplyAll()
		{
			int changed = 0, skipped = 0;
			foreach (var livery in CollectLiveries())
			{
				var prefab = livery.prefab;
				if (prefab == null)
				{
					ModLog.Warn("Livery " + livery.id + " has no prefab – skipped.");
					continue;
				}

				if (adjusted.Contains(prefab.GetInstanceID()))
				{
					skipped++;
					continue;
				}

				if (Shift(prefab, livery.id))
				{
					adjusted.Add(prefab.GetInstanceID());
					changed++;
				}
			}

			if (changed > 0)
				ModLog.Info($"Bogies moved {OffsetMeters * 100f:0} cm inwards on {changed} car prefab(s).");
			else if (skipped > 0)
				ModLog.Debug($"World load: {skipped} car prefab(s) already adjusted.");
		}

		private static List<TrainCarLivery> CollectLiveries()
		{
			var result = new List<TrainCarLivery>();
			foreach (var type in Targets)
			{
				TrainCarLivery? livery = null;
				try { livery = type.ToV2(); }
				catch (Exception e) { ModLog.Warn($"Car type {type} ({(int)type}) not found: {e.Message}"); }

				if (livery == null)
				{
					ModLog.Warn($"Car type {type} ({(int)type}) not found – skipped.");
					continue;
				}

				var parent = livery.parentType;
				if (parent != null && parent.liveries != null)
				{
					foreach (var l in parent.liveries)
						if (l != null && !result.Contains(l))
							result.Add(l);
				}
				else if (!result.Contains(livery))
				{
					result.Add(livery);
				}
			}
			return result;
		}

		// =========================
		// EIN PREFAB
		// =========================
		private static bool Shift(GameObject prefab, string id)
		{
			Transform root = prefab.transform;
			var bogies = prefab.GetComponentsInChildren<Bogie>(true);
			if (bogies.Length != 2)
			{
				ModLog.Warn($"{id}: expected 2 bogies, found {bogies.Length} – skipped.");
				return false;
			}

			float z0 = CarZ(root, bogies[0].transform.position);
			float z1 = CarZ(root, bogies[1].transform.position);
			Transform front = z0 >= z1 ? bogies[0].transform : bogies[1].transform;
			Transform rear = z0 >= z1 ? bogies[1].transform : bogies[0].transform;
			float zFront = Mathf.Max(z0, z1);
			float zRear = Mathf.Min(z0, z1);

			// Sicherheitsabstand: Drehgestelle dürfen sich nicht zu nahe kommen
			float before = zFront - zRear;
			float after = before - 2f * OffsetMeters;
			if (after < 3f)
			{
				ModLog.Warn($"{id}: bogie distance {before:0.00} m too short for offset – skipped.");
				return false;
			}

			MoveAlongCar(root, front, -OffsetMeters);
			MoveAlongCar(root, rear, +OffsetMeters);
			int colliders = ShiftBogieColliders(root, zFront, zRear, id);

			ModLog.Debug($"{id}: bogie pivots {before:0.000} m → {after:0.000} m apart " +
				$"(front z {zFront:0.000} → {zFront - OffsetMeters:0.000}, rear z {zRear:0.000} → {zRear + OffsetMeters:0.000}), " +
				$"{colliders} derail collider(s) moved");
			return true;
		}

		/// <summary>Längsposition im Wagen-Koordinatensystem.</summary>
		private static float CarZ(Transform root, Vector3 world) => root.InverseTransformPoint(world).z;

		/// <summary>Verschiebung entlang der Wagenlängsachse als Weltvektor.</summary>
		private static Vector3 AlongCar(Transform root, float dz) => root.TransformVector(new Vector3(0f, 0f, dz));

		private static void MoveAlongCar(Transform root, Transform t, float dz)
		{
			t.position += AlongCar(root, dz);
		}

		// Ersatz-Kollider der Drehgestelle (nur bei entgleisten Wagen aktiv) mit versetzen
		private static int ShiftBogieColliders(Transform root, float zFront, float zRear, string id)
		{
			Transform? bogiesRoot = FindBogieColliders(root);
			if (bogiesRoot == null)
			{
				ModLog.Debug($"{id}: no {CollidersRootName}/{BogieCollidersName} found.");
				return 0;
			}

			float mid = (zFront + zRear) * 0.5f;
			float half = (zFront - zRear) * 0.5f;
			var movedTransforms = new HashSet<Transform>();
			int count = 0;

			foreach (var col in bogiesRoot.GetComponentsInChildren<Collider>(true))
			{
				Vector3 localCenter = col switch
				{
					BoxCollider b => b.center,
					SphereCollider s => s.center,
					CapsuleCollider c => c.center,
					_ => Vector3.zero
				};
				float cz = CarZ(root, col.transform.TransformPoint(localCenter));

				// Kollider in der Wagenmitte (gehört zu keinem Drehgestell) bleibt
				if (Mathf.Abs(cz - mid) < half * 0.5f)
				{
					ModLog.Debug($"{id}: collider '{col.name}' near car centre – not moved.");
					continue;
				}

				Vector3 world = AlongCar(root, cz > mid ? -OffsetMeters : OffsetMeters);
				Vector3 local = col.transform.InverseTransformVector(world);
				switch (col)
				{
					case BoxCollider b:
						b.center += local;
						break;
					case SphereCollider s:
						s.center += local;
						break;
					case CapsuleCollider c:
						c.center += local;
						break;
					default:
						// z. B. MeshCollider: ganzes Objekt verschieben (nur einmal, nie den [bogies]-Ordner selbst)
						if (col.transform == bogiesRoot || !movedTransforms.Add(col.transform))
						{
							ModLog.Debug($"{id}: collider '{col.name}' ({col.GetType().Name}) could not be moved.");
							continue;
						}
						col.transform.position += world;
						break;
				}
				count++;
			}
			return count;
		}

		private static Transform? FindBogieColliders(Transform root)
		{
			foreach (var t in root.GetComponentsInChildren<Transform>(true))
				if (t.name == BogieCollidersName && t.parent != null && t.parent.name == CollidersRootName)
					return t;
			return null;
		}
	}
}
