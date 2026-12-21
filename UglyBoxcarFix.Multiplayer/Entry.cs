//FILE:		Entry.cs

using System;
using System.Text;
using MPAPI;
using MPAPI.Interfaces;
using MPAPI.Interfaces.Packets;
using MPAPI.Types;

namespace UglyBoxcarFix.Multiplayer
{
	/// <summary>Kennung des Hosts (Version + Versatz + Wagentypen) als UTF-8.</summary>
	public class UglyBoxcarFixSignaturePacket : IPacket
	{
		public byte[] Data { get; set; } = Array.Empty<byte>();
	}

	// =========================
	// EINSTIEG (per Reflection aus UglyBoxcarFix.Mp aufgerufen)
	// =========================
	public static class Entry
	{
		private static IServer? server;
		private static bool initialized;

		public static bool Init()
		{
			if (initialized)
				return true;

			// Schutz: die Hauptmod muss dieselbe, von UMM geladene Assembly sein
			if (Main.Mod == null)
				return false;

			if (!MultiplayerAPI.IsMultiplayerLoaded || MultiplayerAPI.Instance == null)
				return false;

			// Host und alle Clients brauchen die Mod (gleiche Drehgestell-Positionen auf allen Rechnern)
			MultiplayerAPI.Instance.SetModCompatibility(Mp.ModId, MultiplayerCompatibility.All);

			MultiplayerAPI.ServerStarted += OnServerStarted;
			MultiplayerAPI.ServerStopped += OnServerStopped;
			MultiplayerAPI.ClientStarted += OnClientStarted;
			MultiplayerAPI.ClientStopped += OnClientStopped;

			// bereits laufende Sitzung sofort übernehmen
			if (MultiplayerAPI.Server != null)
				OnServerStarted(MultiplayerAPI.Server);
			if (MultiplayerAPI.Client != null)
				OnClientStarted(MultiplayerAPI.Client);

			Mp.Register(new Bridge());
			initialized = true;
			Mp.Log($"API {MultiplayerAPI.LoadedApiVersion}, Multiplayer {MultiplayerAPI.MultiplayerVersion}");
			return true;
		}

		// =========================
		// EREIGNISSE
		// =========================
		private static void OnServerStarted(IServer s)
		{
			server = s;

			// Clients senden nichts – Registrierung nur, damit der Pakettyp bekannt ist
			s.RegisterPacket<UglyBoxcarFixSignaturePacket>((packet, sender) => { });

			// neu verbundener Spieler bekommt die Kennung des Hosts
			s.OnPlayerReady += player =>
			{
				try
				{
					var data = Encoding.UTF8.GetBytes(Mp.Signature);
					s.SendPacketToPlayer(new UglyBoxcarFixSignaturePacket { Data = data }, player, true);
				}
				catch (Exception e)
				{
					Mp.Log("send to new player failed: " + e.Message);
				}
			};

			Mp.Log("server started → this instance is host");
		}

		private static void OnServerStopped()
		{
			server = null;
		}

		private static void OnClientStarted(IClient client)
		{
			client.RegisterPacket<UglyBoxcarFixSignaturePacket>(packet =>
			{
				// der lokale Client des Hosts prüft nichts
				if (Bridge.HostNow())
					return;
				Mp.OnHostSignature(Encoding.UTF8.GetString(packet.Data ?? Array.Empty<byte>()));
			});
		}

		private static void OnClientStopped()
		{
			Mp.OnClientStopped();
		}

		// =========================
		// ROLLE
		// =========================
		private sealed class Bridge : IMultiplayerBridge
		{
			public bool IsHost => HostNow();

			public bool IsClient
			{
				get
				{
					var api = MultiplayerAPI.Instance;
					return api != null && api.IsConnected && !api.IsHost;
				}
			}

			public static bool HostNow()
			{
				var api = MultiplayerAPI.Instance;
				return api != null && api.IsConnected && api.IsHost && server != null;
			}
		}
	}
}
