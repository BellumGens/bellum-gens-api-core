using System.Globalization;
using System.Net;
using System.Resources;

namespace BellumGens.Api.Core.Localization
{
	/// <summary>
	/// The texts the API writes itself, in emails and push notifications, from <c>Resources/ServerText.&lt;language&gt;.resx</c>.
	/// They go to a recipient who is often not the one making the request (a check-in reminder, a shipped order), so they
	/// are picked by the recipient's stored language rather than the request's. A missing translation falls back to English.
	/// </summary>
	public static class ServerText
	{
		private static readonly ResourceManager _resources = new("BellumGens.Api.Core.Resources.ServerText", typeof(ServerText).Assembly);

		/// <summary>The text of <paramref name="key"/> in <paramref name="language"/>, or in English when it is not supported.</summary>
		public static string Get(string key, string language)
		{
			return _resources.GetString(key, Culture(language));
		}

		/// <summary>The text of <paramref name="key"/> with its placeholders filled in, HTML-encoded since the texts are HTML.</summary>
		public static string Format(string key, string language, params object[] args)
		{
			object[] encoded = new object[args.Length];
			for (int i = 0; i < args.Length; i++)
			{
				encoded[i] = WebUtility.HtmlEncode(args[i]?.ToString() ?? string.Empty);
			}
			return string.Format(Culture(language), Get(key, language), encoded);
		}

		/// <summary>The text of <paramref name="key"/> with its placeholders filled in, for plain text such as an email subject.</summary>
		public static string FormatPlain(string key, string language, params object[] args)
		{
			return string.Format(Culture(language), Get(key, language), args);
		}

		public static CultureInfo Culture(string language)
		{
			return CultureInfo.GetCultureInfo(SupportedLanguages.Normalize(language));
		}
	}
}
