using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BellumGens.Api.Core.Localization
{
	/// <summary>
	/// The languages the front-end apps are built in. Keep in sync with <c>LANGUAGES</c> in the front end's
	/// <c>projects/common/src/lib/languages/languages.ts</c>.
	/// </summary>
	public static class SupportedLanguages
	{
		/// <summary>The language the API falls back to, and the one the English texts are written in.</summary>
		public const string Default = "en";

		public static readonly IReadOnlyList<string> Codes = new[] { "en", "bg", "de", "fr", "nl", "nb", "sv", "pl", "ro" };

		/// <summary>Language tags that are served by a language with a different code.</summary>
		private static readonly IReadOnlyDictionary<string, string> _aliases = new Dictionary<string, string>
		{
			// Generic Norwegian and Nynorsk readers get Bokmål.
			["no"] = "nb",
			["nn"] = "nb"
		};

		/// <summary>The cultures the request localization accepts: the supported languages and their aliases.</summary>
		public static readonly IReadOnlyList<CultureInfo> RequestCultures =
			Codes.Concat(_aliases.Keys).Select(CultureInfo.GetCultureInfo).ToList();

		/// <summary>
		/// Maps a language tag (<c>de-AT</c>, <c>nb_NO</c>, <c>NO</c>) to a supported language code,
		/// or <see cref="Default"/> when the language is not supported.
		/// </summary>
		public static string Normalize(string tag)
		{
			if (string.IsNullOrWhiteSpace(tag))
			{
				return Default;
			}
			string language = tag.Trim().Split('-', '_')[0].ToLowerInvariant();
			if (_aliases.TryGetValue(language, out string alias))
			{
				language = alias;
			}
			return Codes.Contains(language) ? language : Default;
		}

		/// <summary>The supported language of the current request, as resolved from its Accept-Language header.</summary>
		public static string Current => Normalize(CultureInfo.CurrentUICulture.Name);
	}
}
