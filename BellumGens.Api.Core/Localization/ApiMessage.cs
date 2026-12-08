using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace BellumGens.Api.Core.Localization
{
	/// <summary>
	/// A message for the user that the client translates. <see cref="Code"/> is stable and is what the client looks up,
	/// <see cref="Message"/> is the English text for clients that don't know the code, and <see cref="Params"/> holds the
	/// values the text is built from. The catalog of messages is <see cref="ApiMessages"/>.
	/// </summary>
	public sealed class ApiMessage
	{
		public ApiMessage(string code, string message, IReadOnlyDictionary<string, object> parameters = null)
		{
			Code = code;
			Message = message;
			Params = parameters;
		}

		public string Code { get; }

		public string Message { get; }

		[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
		public IReadOnlyDictionary<string, object> Params { get; }

		/// <summary>Returns a copy of this message with one more parameter.</summary>
		public ApiMessage With(string name, object value)
		{
			Dictionary<string, object> parameters = Params?.ToDictionary(p => p.Key, p => p.Value) ?? new Dictionary<string, object>();
			parameters[name] = value;
			return new ApiMessage(Code, Message, parameters);
		}

		public override string ToString() => Message;
	}
}
