using System;
using System.Security.Cryptography;

namespace SailwindMP;

// Per connection encryption: AES-256-CBC + HMAC-SHA256, separate keys per direction, replay protection.
// Packet: [class 1][sequence 8][IV 16][ciphertext][MAC 16]. The same file is used by client and server.
internal sealed class SecureChannel
{
	public const int SecretSize = 32;

	private const int HeaderSize = 25;

	private const int MacSize = 16;

	private readonly byte[] sendKey;

	private readonly byte[] receiveKey;

	private readonly HMACSHA256 sendMac;

	private readonly HMACSHA256 receiveMac;

	private readonly Aes aes = Aes.Create();

	private static readonly RandomNumberGenerator Random = RandomNumberGenerator.Create();

	private ulong sentReliable;

	private ulong sentUnreliable;

	private ulong lastReliable;

	private ulong highUnreliable;

	private ulong seenUnreliable;

	public SecureChannel(byte[] secret, bool isServer)
	{
		string mine = isServer ? "s2c" : "c2s";
		string theirs = isServer ? "c2s" : "s2c";
		sendKey = Derive(secret, mine + "-enc");
		receiveKey = Derive(secret, theirs + "-enc");
		sendMac = new HMACSHA256(Derive(secret, mine + "-mac"));
		receiveMac = new HMACSHA256(Derive(secret, theirs + "-mac"));
	}

	public static byte[] RandomBytes(int count)
	{
		byte[] data = new byte[count];
		Random.GetBytes(data);
		return data;
	}

	private static byte[] Derive(byte[] secret, string label)
	{
		using HMACSHA256 hmac = new HMACSHA256(secret);
		return hmac.ComputeHash(System.Text.Encoding.ASCII.GetBytes(label));
	}

	public byte[] Seal(byte[] plain, bool reliable)
	{
		ulong sequence = reliable ? ++sentReliable : ++sentUnreliable;
		byte[] iv = RandomBytes(16);
		byte[] cipher;
		using (ICryptoTransform encryptor = aes.CreateEncryptor(sendKey, iv))
		{
			cipher = encryptor.TransformFinalBlock(plain, 0, plain.Length);
		}
		byte[] packet = new byte[HeaderSize + cipher.Length + MacSize];
		packet[0] = (byte)(reliable ? 1 : 0);
		for (int i = 0; i < 8; i++)
		{
			packet[1 + i] = (byte)(sequence >> (i * 8));
		}
		Buffer.BlockCopy(iv, 0, packet, 9, 16);
		Buffer.BlockCopy(cipher, 0, packet, HeaderSize, cipher.Length);
		byte[] mac = sendMac.ComputeHash(packet, 0, HeaderSize + cipher.Length);
		Buffer.BlockCopy(mac, 0, packet, HeaderSize + cipher.Length, MacSize);
		return packet;
	}

	// Returns null when the packet was forged, altered or replayed
	public byte[] Open(byte[] packet)
	{
		int cipherLength = packet.Length - HeaderSize - MacSize;
		if (cipherLength < 16 || cipherLength % 16 != 0)
		{
			return null;
		}
		byte[] mac = receiveMac.ComputeHash(packet, 0, HeaderSize + cipherLength);
		int difference = 0;
		for (int i = 0; i < MacSize; i++)
		{
			difference |= mac[i] ^ packet[HeaderSize + cipherLength + i];
		}
		if (difference != 0)
		{
			return null;
		}
		ulong sequence = 0;
		for (int i = 0; i < 8; i++)
		{
			sequence |= (ulong)packet[1 + i] << (i * 8);
		}
		if (!AcceptSequence(sequence, packet[0] == 1))
		{
			return null;
		}
		byte[] iv = new byte[16];
		Buffer.BlockCopy(packet, 9, iv, 0, 16);
		using ICryptoTransform decryptor = aes.CreateDecryptor(receiveKey, iv);
		return decryptor.TransformFinalBlock(packet, HeaderSize, cipherLength);
	}

	private bool AcceptSequence(ulong sequence, bool reliable)
	{
		if (reliable)
		{
			if (sequence <= lastReliable)
			{
				return false;
			}
			lastReliable = sequence;
			return true;
		}
		if (sequence > highUnreliable)
		{
			ulong shift = sequence - highUnreliable;
			seenUnreliable = (shift >= 64) ? 1UL : ((seenUnreliable << (int)shift) | 1UL);
			highUnreliable = sequence;
			return true;
		}
		ulong age = highUnreliable - sequence;
		if (age >= 64 || (seenUnreliable & (1UL << (int)age)) != 0)
		{
			return false;
		}
		seenUnreliable |= 1UL << (int)age;
		return true;
	}
}
