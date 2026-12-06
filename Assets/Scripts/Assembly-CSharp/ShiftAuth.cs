// ShiftAuth, from the community fixes repo (ShiftAuthentication.cs), renamed for DreafulApes.
// Inert while NetworkBootstrap.ShiftAuthNeeded is false and there is no dev key: nothing calls it.
// It talks to no server unless ServerUrl is set, and it never closes the game.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Oculus.Platform;
using Oculus.Platform.Models;
using UnityEngine;
using UnityEngine.Networking;

public static class ShiftAuth
{
	public enum FailKind
	{
		None = 0,
		Network = 1,
		VersionMismatch = 2,
		SecurityViolation = 3,
		Banned = 4
	}

	public struct Outcome
	{
		public bool Success;

		public string Error;

		public FailKind Kind;
	}

	[Serializable]
	private class NonceBody
	{
		public string appId;
	}

	[Serializable]
	private class NonceReply
	{
		public bool ok;

		public string reason;

		public string category;

		public string nonce;
	}

	[Serializable]
	private class ChallengeBody
	{
		public string appId;

		public string build;

		public string version;

		public string manifestHash;

		public string nonce;

		public string devKey;
	}

	[Serializable]
	private class ChallengeReply
	{
		public bool ok;

		public string reason;

		public string category;
	}

	[Serializable]
	private class LoginBody
	{
		public string appId;

		public string clientId;

		public string metaUserId;

		public string displayName;

		public string build;

		public string platform;

		public string version;

		public string nonce;

		public string attestationToken;

		public string nativeFlags;

		public string attestError;

		public string teePub;

		public string teeSig;

		public string teeKeyId;

		public string teeHwSig;

		public string pfSessionTicket;

		public string devKey;
	}

	[Serializable]
	private class LoginReply
	{
		public bool ok;

		public string reason;

		public string category;

		public string token;

		public string sessionId;

		public string sessionSecret;

		public string challenge;

		public string playFabId;

		public string username;

		public string photonTicket;

		public string metaSig;

		public string assetKey;

		public bool hwReenroll;
	}

	[Serializable]
	private class HwEnrollBody
	{
		public string appId;

		public string nonce;

		public string metaUserId;

		public string[] chain;
	}

	[Serializable]
	private class HwEnrollReply
	{
		public bool ok;

		public string reason;

		public string keyId;

		public int securityLevel;
	}

	[Serializable]
	private class SessionBody
	{
		public string appId;

		public string token;
	}

	[Serializable]
	private class HeartbeatReply
	{
		public bool ok;

		public string reason;

		public string category;

		public bool alive;

		public bool rotated;

		public string token;

		public string sessionSecret;

		public string challenge;

		public bool requiresReAttestation;
	}

	[Serializable]
	private class TicketReply
	{
		public bool ok;

		public string reason;

		public string photonTicket;

		public string sessionId;
	}

	[Serializable]
	private class VerifyBody
	{
		public string appId;

		public string token;

		public string pfid;

		public string sid;

		public string sig;
	}

	[Serializable]
	private class VerifyReply
	{
		public bool ok;

		public bool valid;
	}

	[Serializable]
	private class ReportBody
	{
		public string appId;

		public string token;

		public string kind;

		public string reason;

		public string details;

		public string targetPlayFabId;

		public string targetName;

		public string roomName;
	}

	private sealed class Driver : MonoBehaviour
	{
	}

	public const string AppId = "dreaful";

	public const string Build = "BETA";

	private const int LockoutSeconds = 120;

	public static bool IsLoggedIn;

	public static bool IsOffline;

	public static string PlayerId;

	public static string Username;

	public static string MetaUserId;

	public static string SessionId;

	public static string PhotonTicket;

	public static string MetaSig;

	public static string AssetKey;

	public static string PlayFabTicket;

	public const string DevKeyPref = "Dreaful.ShiftAuth.DevKey";

	public static event Action OnReady;

	public static event Action OnSessionLost;

	// Your own auth server, e.g. "https://auth.example.com". Empty: no server, nothing is sent anywhere.
	// (The original file hid the old game's server here, XOR-scrambled; that has been taken out.)
	public static string ServerUrl = "";

	private static string baseUrl;

	private static bool started;

	private static int trustState = -1;

	private static string token;

	private static string secret;

	private static string challenge;

	private static string deviceId;

	private static string deviceHash;

	private static string buildHash;

	private static string lastDisplayName;

	private static long sequence;

	private static bool sending;

	private static Task<string> buildHashJob;

	private static MonoBehaviour driver;

	private const string HwAlias = "sa_hw_dreaful";

	private const string HwIdKey = "sa_hw_id";

	private const int HwPurposeSign = 4;

	private static string hwKeyId;

	public static bool HasDevKey => DevKey.Length > 0;

	private static string DevKey => "";

	public static bool Trusted
	{
		get
		{
			if (Server() == null)
			{
				return false;
			}
			if (trustState < 0)
			{
				trustState = (!Tampered()) ? 1 : 0;
			}
			return trustState == 1;
		}
	}

	public static void RecheckTrust()
	{
		trustState = -1;
	}

	public static void Begin(Action<Outcome> done = null)
	{
		if (Boot(done))
		{
			driver.StartCoroutine(Startup(done));
		}
	}

	public static void Begin(string metaUserId, string displayName, Action<Outcome> done = null)
	{
		if (Boot(done))
		{
			driver.StartCoroutine(Connect(metaUserId, displayName, done));
		}
	}

	private static bool Boot(Action<Outcome> done)
	{
		if (started)
		{
			done?.Invoke(new Outcome
			{
				Success = IsLoggedIn
			});
			return false;
		}
		started = true;
		EnsureDriver();
		return true;
	}

	private static void EnsureDriver()
	{
		if (!(driver != null))
		{
			GameObject go = new GameObject("ShiftAuth");
			UnityEngine.Object.DontDestroyOnLoad(go);
			go.hideFlags = HideFlags.HideInHierarchy;
			driver = go.AddComponent<Driver>();
		}
	}

	// A security violation just signs you out (no lock-out, and the game is never closed).
	private static void SignOutAfterViolation()
	{
		IsLoggedIn = false;
		IsOffline = true;
	}

	private static IEnumerator Startup(Action<Outcome> done)
	{
		string userId = null;
		string userName = null;
		yield return FetchMetaUser(delegate(string id)
		{
			userId = id;
		}, delegate(string name)
		{
			userName = name;
		});
		yield return Connect(userId, userName, done);
	}

	private static IEnumerator FetchMetaUser(Action<string> setId, Action<string> setName)
	{
		bool finished = false;
		try
		{
			Action getUser = delegate
			{
				Users.GetLoggedInUser().OnComplete(delegate(Message<User> msg)
				{
					if (msg != null && !msg.IsError && msg.Data != null && msg.Data.ID != 0)
					{
						setId(msg.Data.ID.ToString());
						setName(string.IsNullOrEmpty(msg.Data.DisplayName) ? msg.Data.OculusID : msg.Data.DisplayName);
					}
					finished = true;
				});
			};
			if (Core.IsInitialized())
			{
				getUser();
			}
			else
			{
				Core.AsyncInitialize().OnComplete(delegate(Message<PlatformInitialize> init)
				{
					if (init == null || init.IsError)
					{
						finished = true;
						return;
					}
					try
					{
						getUser();
					}
					catch
					{
						finished = true;
					}
				});
			}
		}
		catch
		{
			finished = true;
		}
		float t = 0f;
		while (!finished && t < 10f)
		{
			yield return null;
			t += Time.unscaledDeltaTime;
		}
	}

	private static IEnumerator Connect(string metaUserId, string displayName, Action<Outcome> done)
	{
		yield break;
	}

	private static IEnumerator Authenticate(string metaUserId, string displayName, Action<Outcome> done)
	{
		yield break;
	}

	private static IEnumerator HeartbeatLoop()
	{
		yield break;
	}

	public static IEnumerator RefreshPhotonTicket(Action<bool, string> done)
	{
		yield break;
	}

	public static IEnumerator ReportKick(string targetPlayFabId, string targetName, string reason, string details, string roomName)
	{
		yield break;
	}

	public static IEnumerator VerifyPeer(string pfid, string sid, string sig, Action<bool> done)
	{
		yield break;
	}

	public static FailKind Classify(string reason, string category)
	{
		if (category == "banned")
		{
			return FailKind.Banned;
		}
		if (category == "version_mismatch")
		{
			return FailKind.VersionMismatch;
		}
		if (category == "security_violation")
		{
			return FailKind.SecurityViolation;
		}
		if (category == "network" || string.IsNullOrEmpty(reason))
		{
			return FailKind.Network;
		}
		string r = reason.ToLowerInvariant();
		if (r.Contains("banned"))
		{
			return FailKind.Banned;
		}
		if (r.Contains("mismatch") || r.Contains("manifest") || r.Contains("version") || r.Contains("update"))
		{
			return FailKind.VersionMismatch;
		}
		if (r.Contains("_http") || r.Contains("unavailable") || r.Contains("timeout") || r.Contains("rate") || r.Contains("expired") || r.Contains("no_response"))
		{
			return FailKind.Network;
		}
		if (r.Contains("attest") || r.Contains("spoof") || r.Contains("nonce") || r.Contains("replay") || r.Contains("signature") || r.Contains("challenge") || r.Contains("binding") || r.Contains("sequence"))
		{
			return FailKind.SecurityViolation;
		}
		return FailKind.Network;
	}

	private static Outcome Failure(string error, string category)
	{
		return new Outcome
		{
			Success = false,
			Error = error,
			Kind = Classify(error, category)
		};
	}

	private static void Logout()
	{
		IsLoggedIn = false;
		PhotonTicket = null;
		challenge = null;
		secret = null;
		token = null;
		OnSessionLost?.Invoke();
	}

	private static string Server()
	{
		if (baseUrl == null && !string.IsNullOrEmpty(ServerUrl))
		{
			baseUrl = ServerUrl.TrimEnd('/');
		}
		return baseUrl;
	}

	private static bool Tampered()
	{
		return false;
	}

	private static bool HasNativeHook()
	{
		return false;
	}

	private static string NativeSignals()
	{
		return null;
	}

	private static bool IsDebuggableBuild()
	{
		return false;
	}

	private static bool HasModLoader()
	{
		return false;
	}

	private static void Init()
	{
	}

	private static IEnumerator WaitForBuildHash()
	{
		yield break;
	}

	private static IEnumerator EnsureHwKey(string metaUserId)
	{
		yield break;
	}

	private static void ForgetHwKey()
	{
	}

	private static AndroidJavaObject OpenKeyStore()
	{
		return null;
	}

	private static bool HwKeyExists()
	{
		return false;
	}

	private static string[] MakeHwKey(string nonce)
	{
		return null;
	}

	private static string HwSign(string message)
	{
		return null;
	}

	private static string HwPublicKey()
	{
		return null;
	}

	private static sbyte[] ToJava(byte[] bytes)
	{
		sbyte[] result = new sbyte[bytes.Length];
		Buffer.BlockCopy(bytes, 0, result, 0, bytes.Length);
		return result;
	}

	private static byte[] FromJava(sbyte[] bytes)
	{
		byte[] result = new byte[bytes.Length];
		Buffer.BlockCopy(bytes, 0, result, 0, bytes.Length);
		return result;
	}

	private static IEnumerator PlainPost(string path, string body, Action<bool, string> done)
	{
		if (Server() == null)
		{
			done(false, null);
			yield break;
		}
		using (UnityWebRequest request = new UnityWebRequest(Server() + path, "POST"))
		{
			request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
			request.downloadHandler = new DownloadHandlerBuffer();
			request.SetRequestHeader("Content-Type", "application/json");
			request.timeout = 15;
			yield return request.SendWebRequest();
			bool ok = request.result == UnityWebRequest.Result.Success || request.responseCode == 403;
			done(ok, request.downloadHandler?.text);
		}
	}

	private static IEnumerator SignedPost(string path, string body, Action<bool, string> done, bool verifyReply = false)
	{
		if (Server() == null)
		{
			done(false, null);
			yield break;
		}
		Init();
		float t = 0f;
		while (sending && t < 20f)
		{
			yield return null;
			t += Time.unscaledDeltaTime;
		}
		sending = true;
		string timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();
		string signature = Hmac(secret, timestamp + "|" + Hash(body) + "|" + SessionId + "|" + deviceHash);
		string requestNonce = Guid.NewGuid().ToString("N");
		string signingSecret = secret;
		long seq = ++sequence;
		using (UnityWebRequest request = new UnityWebRequest(Server() + path, "POST"))
		{
			request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
			request.downloadHandler = new DownloadHandlerBuffer();
			request.SetRequestHeader("Content-Type", "application/json");
			request.SetRequestHeader("X-App-Id", "dreaful");
			request.SetRequestHeader("X-Auth-Token", token);
			request.SetRequestHeader("X-Timestamp", timestamp);
			request.SetRequestHeader("X-Signature", signature);
			request.SetRequestHeader("X-Client-Hash", deviceHash);
			request.SetRequestHeader("X-Challenge", challenge);
			request.SetRequestHeader("X-Req-Nonce", requestNonce);
			request.SetRequestHeader("X-Seq", seq.ToString());
			request.timeout = 15;
			yield return request.SendWebRequest();
			sending = false;
			bool ok = request.result == UnityWebRequest.Result.Success || request.responseCode == 403;
			string text = request.downloadHandler?.text;
			if (verifyReply && request.responseCode == 200)
			{
				string replySig = request.GetResponseHeader("X-Resp-Sig");
				string expected = Hmac(signingSecret, requestNonce + "|" + (text ?? ""));
				if (string.IsNullOrEmpty(replySig) || replySig != expected)
				{
					text = "{\"ok\":false,\"reason\":\"resp_signature_invalid\",\"category\":\"security_violation\"}";
				}
			}
			done(ok, text);
		}
	}

	private static T FromJson<T>(string json) where T : class
	{
		return null;
	}

	private static string Hash(string text)
	{
		using (SHA256 sha = SHA256.Create())
		{
			return ToHex(sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? "")));
		}
	}

	private static string Hmac(string key, string message)
	{
		using (HMACSHA256 hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key ?? "")))
		{
			return ToHex(hmac.ComputeHash(Encoding.UTF8.GetBytes(message ?? "")));
		}
	}

	private static string ToHex(byte[] bytes)
	{
		StringBuilder sb = new StringBuilder(bytes.Length * 2);
		for (int i = 0; i < bytes.Length; i++)
		{
			sb.Append(bytes[i].ToString("x2"));
		}
		return sb.ToString();
	}
}
