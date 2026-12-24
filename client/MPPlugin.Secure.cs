using System;
using System.Net;
using System.Security.Cryptography;
using BepInEx.Configuration;
using LiteNetLib;
using LiteNetLib.Utils;
using UnityEngine;

namespace SailwindMP;

// Encrypted connection: ask the server for its public key, pin it, then connect with a fresh session key
public partial class MPPlugin
{
	private ConfigEntry<string> cfgServerKeys;

	private SecureChannel secure;

	private IPEndPoint keyServer;

	private NetDataWriter pendingAuthBody;

	private float nextKeyRequest;

	private int keyRequests;

	private void SecureSend(NetDataWriter w, DeliveryMethod method)
	{
		if (serverPeer != null && secure != null)
		{
			serverPeer.Send(secure.Seal(w.CopyData(), method != DeliveryMethod.Unreliable), method);
		}
	}

	private void BeginKeyRequest(NetDataWriter authBody)
	{
		keyServer = NetUtils.MakeEndPoint(cfgHostIp.Value, cfgPort.Value);
		pendingAuthBody = authBody;
		keyRequests = 0;
		nextKeyRequest = 0f;
	}

	private void ResetSecurity()
	{
		secure = null;
		pendingAuthBody = null;
		keyServer = null;
	}

	private void KeyRequestTick()
	{
		if (pendingAuthBody == null || Time.unscaledTime < nextKeyRequest)
		{
			return;
		}
		if (++keyRequests > 6)
		{
			FailKeyRequest("The server did not answer (offline, or older than version " + ModVersion + ").", true);
			return;
		}
		nextKeyRequest = Time.unscaledTime + 1f;
		NetDataWriter w = new NetDataWriter();
		w.Put("SWMP_KEY");
		w.Put(new byte[300]); // padding: the reply is never larger than the request
		net.SendUnconnectedMessage(w, keyServer);
	}

	private void FailKeyRequest(string reason, bool canRetry)
	{
		pendingAuthBody = null;
		lastDisconnectReason = reason;
		Logger.LogWarning((object)reason);
		if (canRetry && reconnecting && reconnectTries < 5)
		{
			reconnectTries++;
			reconnectAt = Time.unscaledTime + 4f;
		}
		else
		{
			CancelReconnect();
			PushToast(reason, ToastKind.Error);
		}
		pendingStop = true;
	}

	private void OnServerKey(IPEndPoint ep, NetPacketReader r)
	{
		if (pendingAuthBody == null || !ep.Equals(keyServer))
		{
			return;
		}
		byte[] modulus = r.GetBytesWithLength();
		byte[] exponent = r.GetBytesWithLength();
		if (!TrustServerKey(modulus))
		{
			FailKeyRequest("Server key CHANGED, connection refused. If the server was reinstalled, clear Security/ServerKeys in the mod config.", false);
			return;
		}
		byte[] secret = SecureChannel.RandomBytes(SecureChannel.SecretSize);
		byte[] wrapped;
		using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
		{
			rsa.ImportParameters(new RSAParameters { Modulus = modulus, Exponent = exponent });
			wrapped = rsa.Encrypt(secret, true);
		}
		secure = new SecureChannel(secret, false);
		NetDataWriter w = new NetDataWriter();
		w.Put(ProtocolVersion);
		w.Put(ModVersion);
		w.PutBytesWithLength(wrapped);
		w.Put(secure.Seal(pendingAuthBody.CopyData(), true));
		pendingAuthBody = null;
		serverPeer = net.Connect(keyServer, w);
	}

	// Trust on first use: remember each server key and refuse it if it changes later
	private bool TrustServerKey(byte[] modulus)
	{
		string fingerprint;
		using (SHA256 sha = SHA256.Create())
		{
			fingerprint = BitConverter.ToString(sha.ComputeHash(modulus)).Replace("-", "");
		}
		string server = (cfgHostIp.Value + ":" + cfgPort.Value).ToLowerInvariant().Replace("|", "").Replace("=", "");
		foreach (string entry in cfgServerKeys.Value.Split('|'))
		{
			if (entry.StartsWith(server + "="))
			{
				return entry.Substring(server.Length + 1) == fingerprint;
			}
		}
		cfgServerKeys.Value = (cfgServerKeys.Value.Length == 0 ? "" : cfgServerKeys.Value + "|") + server + "=" + fingerprint;
		return true;
	}
}
