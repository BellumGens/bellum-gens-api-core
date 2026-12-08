using Microsoft.AspNetCore.Identity;
using System.Collections.Generic;

namespace BellumGens.Api.Core.Localization
{
	/// <summary>An Identity error that keeps the values its description is built from, for the client to translate it.</summary>
	public sealed class ApiIdentityError : IdentityError
	{
		public IReadOnlyDictionary<string, object> Params { get; init; }
	}

	/// <summary>
	/// Describes Identity errors with their parameters, so that <see cref="ToApiMessage"/> can send them to the client as
	/// <c>identity.&lt;Code&gt;</c> messages it translates.
	/// </summary>
	public class ApiIdentityErrorDescriber : IdentityErrorDescriber
	{
		public const string CodePrefix = "identity.";

		public static ApiMessage ToApiMessage(IdentityError error)
		{
			return new ApiMessage(CodePrefix + (error.Code ?? nameof(DefaultError)), error.Description, (error as ApiIdentityError)?.Params);
		}

		public override IdentityError InvalidUserName(string userName) => WithParam(base.InvalidUserName(userName), "userName", userName);

		public override IdentityError InvalidEmail(string email) => WithParam(base.InvalidEmail(email), "email", email);

		public override IdentityError DuplicateUserName(string userName) => WithParam(base.DuplicateUserName(userName), "userName", userName);

		public override IdentityError DuplicateEmail(string email) => WithParam(base.DuplicateEmail(email), "email", email);

		public override IdentityError InvalidRoleName(string role) => WithParam(base.InvalidRoleName(role), "role", role);

		public override IdentityError DuplicateRoleName(string role) => WithParam(base.DuplicateRoleName(role), "role", role);

		public override IdentityError UserAlreadyInRole(string role) => WithParam(base.UserAlreadyInRole(role), "role", role);

		public override IdentityError UserNotInRole(string role) => WithParam(base.UserNotInRole(role), "role", role);

		public override IdentityError PasswordTooShort(int length) => WithParam(base.PasswordTooShort(length), "length", length);

		public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => WithParam(base.PasswordRequiresUniqueChars(uniqueChars), "uniqueChars", uniqueChars);

		private static ApiIdentityError WithParam(IdentityError error, string name, object value)
		{
			return new ApiIdentityError
			{
				Code = error.Code,
				Description = error.Description,
				Params = new Dictionary<string, object> { [name] = value }
			};
		}
	}
}
