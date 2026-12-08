using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace BellumGens.Api.Core.Localization
{
	/// <summary>
	/// The body of every error response with a message for the user: an RFC 9457 problem whose <c>detail</c> is the
	/// English text, extended with the <c>code</c> and <c>params</c> of the <see cref="ApiMessage"/> the client translates.
	/// </summary>
	public sealed class ApiProblemDetails : ProblemDetails
	{
		public ApiProblemDetails(ApiMessage message, int status)
		{
			Status = status;
			Detail = message.Message;
			Code = message.Code;
			Params = message.Params;
		}

		public string Code { get; }

		[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
		public IReadOnlyDictionary<string, object> Params { get; }

		/// <summary>The individual problems, when there are several (an order with several invalid lines, a rejected password).</summary>
		[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
		public IReadOnlyList<ApiMessage> Errors { get; init; }
	}
}
