using System.Collections.Generic;

namespace BellumGens.Api.Core.Localization
{
	/// <summary>
	/// Every message the API returns for the user to read. The client translates each one by its code, so a new
	/// message needs a translation in the front end's <c>projects/common/src/services/api-messages.ts</c>,
	/// and a changed meaning needs a new code. The English text is what clients show for codes they don't know.
	/// </summary>
	public static class ApiMessages
	{
		#region General
		public static readonly ApiMessage Generic = new("generic", "Something went wrong. Please try again.");
		public static readonly ApiMessage ValidationFailed = new("validationFailed", "We couldn't validate your submission. Please check it and try again.");
		public static readonly ApiMessage SignInRequired = new("signInRequired", "You need to sign in first.");
		public static readonly ApiMessage ImageUploadFailed = new("imageUploadFailed", "The image could not be uploaded.");
		public static readonly ApiMessage ImageTypeNotSupported = new("imageTypeNotSupported", "This image type is not supported.");
		#endregion

		#region Account
		public static readonly ApiMessage InvalidEmail = new("account.invalidEmail", "The email address is not valid.");
		public static readonly ApiMessage Subscribed = new("account.subscribed", "Subscribed successfully!");
		public static readonly ApiMessage AlreadySubscribed = new("account.alreadySubscribed", "You are already subscribed.");
		public static readonly ApiMessage AlreadySignedUp = new("account.alreadySignedUp", "You have already signed up.");
		public static readonly ApiMessage EarlyBirdClosed = new("account.earlyBirdClosed", "The early bird signup period has ended.");
		public static readonly ApiMessage SubscriptionNotFound = new("account.subscriptionNotFound", "We couldn't find this subscription.");
		public static readonly ApiMessage AccountLockedOut = new("account.lockedOut", "The account is temporarily locked after too many failed login attempts. Please try again in a few minutes.");
		public static readonly ApiMessage InvalidLogin = new("account.invalidLogin", "Invalid username or password, or the email is not verified.");
		public static readonly ApiMessage AccountMismatch = new("account.mismatch", "You can only delete your own account.");
		public static readonly ApiMessage AccountNotSaved = new("account.notSaved", "The account could not be saved.");
		#endregion

		#region Search
		public static readonly ApiMessage SearchSignInRequired = new("search.signInRequired", "You must sign in to search by availability.");
		public static readonly ApiMessage SearchUserAvailabilityRequired = new("search.userAvailabilityRequired", "You must add your availability to your profile to search by it.");
		public static readonly ApiMessage SearchTeamScheduleRequired = new("search.teamScheduleRequired", "The team must add its practice schedule to the team profile to search by it.");
		#endregion

		#region Users
		public static readonly ApiMessage InvalidSteamId = new("user.invalidSteamId", "This is not a valid Steam ID.");
		public static readonly ApiMessage Dota2StatsUnavailable = new("user.dota2StatsUnavailable", "Dota 2 stats could not be retrieved from Steam.");
		public static readonly ApiMessage SteamAccountRequired = new("user.steamAccountRequired", "You need to link a Steam account to set your CS2 roles and map pool.");
		public static readonly ApiMessage InviteNotForUser = new("user.inviteNotForUser", "This invite was not sent to you.");
		#endregion

		#region Teams
		public static readonly ApiMessage TeamMemberRequired = new("team.memberRequired", "You're not a member of this team.");
		public static readonly ApiMessage TeamEditorRequired = new("team.editorRequired", "You need to be a team editor.");
		public static readonly ApiMessage TeamAdminRequired = new("team.adminRequired", "You need to be a team admin.");
		public static readonly ApiMessage TeamGameNotSupported = new("team.gameNotSupported", "Teams can only be created for Counter-Strike or Dota 2.");
		public static readonly ApiMessage TeamMemberNotFound = new("team.memberNotFound", "The team member was not found.");
		public static readonly ApiMessage TeamRoleNotInRoster = new("team.roleNotInRoster", "This role is not part of the team's roster.");
		public static readonly ApiMessage TeamHasActiveRegistration = new("team.hasActiveRegistration", "The team can't be removed while it has an active tournament registration.");
		public static readonly ApiMessage TeamAlreadyMember = new("team.alreadyMember", "You are already a member of this team.");
		public static readonly ApiMessage TeamUserAlreadyMember = new("team.userAlreadyMember", "This user is already a member of this team.");

		public static ApiMessage NotSteamGroupOwner(string group) =>
			new("team.notSteamGroupOwner", $"You are not the owner of the {group} Steam group.", Params(("group", group)));

		public static ApiMessage SteamGroupRegistered(string group) =>
			new("team.steamGroupRegistered", $"The {group} Steam group has already been registered.", Params(("group", group)));

		public static ApiMessage NotTeamAdminOf(string team) =>
			new("team.notAdminOf", $"You are not a team admin of {team}.", Params(("team", team)));

		public static ApiMessage InvalidTeamState(string team) =>
			new("team.invalidState", $"The team {team} could not be updated.", Params(("team", team)));
		#endregion

		#region Strategies
		public static readonly ApiMessage StrategyNotFound = new("strategy.notFound", "The strategy was not found, or you are not a member of its team.");
		public static readonly ApiMessage StrategyCannotEdit = new("strategy.cannotEdit", "You cannot edit this strategy.");
		public static readonly ApiMessage StrategyDeleteRequiresEditor = new("strategy.deleteRequiresEditor", "You need to be a team editor to delete this strategy.");
		public static readonly ApiMessage CommentNotDeleted = new("strategy.commentNotDeleted", "This comment could not be deleted.");
		#endregion

		#region Tournaments
		public static readonly ApiMessage TournamentNotFound = new("tournament.notFound", "Tournament not found.");
		public static readonly ApiMessage NoActiveTournament = new("tournament.noActive", "There is no active tournament.");
		public static readonly ApiMessage InvalidTournament = new("tournament.invalid", "The tournament is not valid.");
		public static readonly ApiMessage BattleTagRequired = new("tournament.battleTagRequired", "Please enter your Battle.net battle tag.");
		public static readonly ApiMessage RegistrationTeamRequired = new("tournament.teamRequired", "Please pick a team in the registration form.");
		public static readonly ApiMessage TeamAlreadyRegistered = new("tournament.teamAlreadyRegistered", "This team is already registered.");
		public static readonly ApiMessage TeamWrongGame = new("tournament.teamWrongGame", "The selected team does not play this tournament's game.");
		public static readonly ApiMessage TournamentTeamAdminRequired = new("tournament.teamAdminRequired", "Only a team admin can register the team for a tournament.");
		public static readonly ApiMessage OwnRegistrationOnly = new("tournament.ownRegistrationOnly", "You can only update your own registration.");
		public static readonly ApiMessage EditOwnTournamentOnly = new("tournament.editOwnOnly", "You can only edit tournaments you created.");
		public static readonly ApiMessage DeleteOwnTournamentOnly = new("tournament.deleteOwnOnly", "You can only delete tournaments you created.");
		public static readonly ApiMessage TournamentNameRequired = new("tournament.nameRequired", "Tournament name is required.");
		public static readonly ApiMessage TournamentMinParticipants = new("tournament.minParticipants", "A tournament needs room for at least 2 participants.");
		public static readonly ApiMessage TournamentEndsBeforeStart = new("tournament.endsBeforeStart", "The tournament can't end before it starts.");
		public static readonly ApiMessage UnknownGame = new("tournament.unknownGame", "Unknown game.");
		public static readonly ApiMessage UnknownTournamentVisibility = new("tournament.unknownVisibility", "Unknown tournament visibility.");
		public static readonly ApiMessage UnknownTournamentStatus = new("tournament.unknownStatus", "Unknown tournament status.");
		public static readonly ApiMessage InviteCodeRequired = new("tournament.inviteCodeRequired", "Please enter an invite code.");
		public static readonly ApiMessage InviteCodeNotFound = new("tournament.inviteCodeNotFound", "There is no tournament with this invite code.");
		public static readonly ApiMessage TournamentClosed = new("tournament.closed", "This tournament is no longer accepting participants.");
		public static readonly ApiMessage TournamentAlreadyJoined = new("tournament.alreadyJoined", "You have already joined this tournament.");
		public static readonly ApiMessage TournamentFull = new("tournament.full", "This tournament is full.");
		public static readonly ApiMessage Dota2TeamRequired = new("tournament.dota2TeamRequired", "Please pick the Dota 2 team you are joining with.");
		public static readonly ApiMessage NotDota2Team = new("tournament.notDota2Team", "The selected team is not a Dota 2 team.");
		public static readonly ApiMessage TeamAlreadyJoined = new("tournament.teamAlreadyJoined", "This team has already joined the tournament.");
		public static readonly ApiMessage CheckedIn = new("tournament.checkedIn", "Check-in successful!");

		public static ApiMessage BattleTagAlreadyRegistered(string battleTag) =>
			new("tournament.battleTagAlreadyRegistered", $"There is already a registration with the battle tag {battleTag}.", Params(("battleTag", battleTag)));

		public static ApiMessage TournamentOverParticipantLimit(int participants, int limit) =>
			new("tournament.overParticipantLimit", $"The tournament already has {participants} participants, more than the new limit of {limit}.", Params(("participants", participants), ("limit", limit)));

		public static ApiMessage RegistrationsReset(int count) =>
			new("tournament.registrationsReset", $"Registrations set to pending: {count}.", Params(("count", count)));

		public static ApiMessage CheckinEmailsSent(int count) =>
			new("tournament.checkinEmailsSent", $"Check-in emails sent: {count}.", Params(("count", count)));
		#endregion

		#region Dota 2 tournaments
		public static readonly ApiMessage Dota2GroupWrongTournament = new("dota2.groupWrongTournament", "Dota 2 groups can only be added to a Dota 2 tournament.");
		public static readonly ApiMessage Dota2MatchTeamsMustDiffer = new("dota2.matchTeamsMustDiffer", "A Dota 2 match needs two different teams.");
		public static readonly ApiMessage Dota2MatchTeamsNotDota2 = new("dota2.matchTeamsNotDota2", "Both teams of a Dota 2 match must be Dota 2 teams.");
		public static readonly ApiMessage Dota2GameTeamNotInMatch = new("dota2.gameTeamNotInMatch", "The Radiant team and the winner of a game must be one of the teams in the match.");
		public static readonly ApiMessage Dota2GroupNotDota2 = new("dota2.groupNotDota2", "The group of the match is not a Dota 2 group.");
		public static readonly ApiMessage Dota2GroupOtherTournament = new("dota2.groupOtherTournament", "The group of the match is in another tournament.");
		public static readonly ApiMessage Dota2SeriesTournamentRequired = new("dota2.seriesTournamentRequired", "A Dota 2 series needs a tournament.");
		public static readonly ApiMessage Dota2SeriesWrongTournament = new("dota2.seriesWrongTournament", "Dota 2 series can only be added to a Dota 2 tournament.");
		public static readonly ApiMessage Dota2GameTeamRemoved = new("dota2.gameTeamRemoved", "A game of the match names a team that is no longer in it. Update or remove the game along with the teams.");
		public static readonly ApiMessage Dota2MatchNotFound = new("dota2.matchNotFound", "The Dota 2 match of this game was not found.");
		#endregion

		#region Shop
		public static readonly ApiMessage PromoCodeRequired = new("shop.promoCodeRequired", "A promo code is required.");
		public static readonly ApiMessage PromoCodeExists = new("shop.promoCodeExists", "This promo code already exists.");
		public static readonly ApiMessage ProductSlugTaken = new("shop.productSlugTaken", "The product could not be saved. Is the slug unique?");
		public static readonly ApiMessage ProductChanged = new("shop.productChanged", "The product changed while it was being saved. Reload it and try again.");
		public static readonly ApiMessage ImageNotPng = new("shop.imageNotPng", "The image must be a base64 encoded PNG data URL.");
		public static readonly ApiMessage OrderChanged = new("shop.orderChanged", "The order changed while it was being updated. Reload it and try again.");
		public static readonly ApiMessage RefundRequiresPaidOrder = new("shop.refundRequiresPaidOrder", "Only paid orders can be refunded.");
		public static readonly ApiMessage RefundNoPayment = new("shop.refundNoPayment", "No completed payment was found for this order.");
		public static readonly ApiMessage RefundRejected = new("shop.refundRejected", "The payment provider rejected the refund.");
		public static readonly ApiMessage PaymentProviderNotConfigured = new("shop.paymentProviderNotConfigured", "The payment provider is not configured.");
		public static readonly ApiMessage WebhookRejected = new("shop.webhookRejected", "The payment provider rejected the webhook registration.");
		public static readonly ApiMessage UseRefundAction = new("shop.useRefundAction", "Use the refund action to refund an order.");
		public static readonly ApiMessage OrderNotPayable = new("shop.orderNotPayable", "This order can no longer be paid.");
		public static readonly ApiMessage PaymentsUnavailable = new("shop.paymentsUnavailable", "Payments are temporarily unavailable.");
		public static readonly ApiMessage PaymentStartFailed = new("shop.paymentStartFailed", "The payment could not be started. Please try again.");
		public static readonly ApiMessage PaymentStarting = new("shop.paymentStarting", "The payment is already being started. Please try again in a moment.");
		public static readonly ApiMessage OrderInvalid = new("shop.orderInvalid", "The order could not be validated.");
		public static readonly ApiMessage NotEnoughStock = new("shop.notEnoughStock", "Not enough stock to fulfil the order.");
		public static readonly ApiMessage OrderChangedWhilePlacing = new("shop.orderChangedWhilePlacing", "Stock or the promo code changed while placing the order. Please try again.");
		public static readonly ApiMessage ProductUnavailable = new("shop.productUnavailable", "This product is no longer available.");
		public static readonly ApiMessage OptionUnavailable = new("shop.optionUnavailable", "The selected option is no longer available.");
		public static readonly ApiMessage OptionRequired = new("shop.optionRequired", "Please choose an option for this product.");
		public static readonly ApiMessage SoldOut = new("shop.soldOut", "Sold out.");
		public static readonly ApiMessage PromoInvalid = new("shop.promoInvalid", "Promo code is invalid.");
		public static readonly ApiMessage PromoExpired = new("shop.promoExpired", "Promo code has expired.");
		public static readonly ApiMessage PromoNotApplicable = new("shop.promoNotApplicable", "Promo code does not apply to these products.");

		public static ApiMessage AddressLimit(int max) =>
			new("shop.addressLimit", $"You can save up to {max} addresses. Remove one first.", Params(("max", max)));

		public static ApiMessage QuantityOutOfRange(int max) =>
			new("shop.quantityOutOfRange", $"Quantity must be between 1 and {max}.", Params(("max", max)));

		public static ApiMessage LowStock(int stock) =>
			new("shop.lowStock", $"Only {stock} left in stock.", Params(("stock", stock)));

		public static ApiMessage PromoMinimumOrder(decimal amount, string currency) =>
			new("shop.promoMinimumOrder", $"Promo code requires a minimum order of {amount:0.00} {currency}.", Params(("amount", amount), ("currency", currency)));

		public static ApiMessage InvalidStatusTransition(string from, string to) =>
			new("shop.invalidStatusTransition", $"An order cannot go from {from} to {to}.", Params(("from", from), ("to", to)));

		/// <summary>A problem of one order line, named by its product so the client can show which line it is about.</summary>
		public static ApiMessage LineProblem(ApiMessage problem, string productName)
		{
			string product = productName ?? "Product";
			return new ApiMessage(problem.Code, $"{product}: {problem.Message}", problem.With("product", product).Params);
		}
		#endregion

		private static IReadOnlyDictionary<string, object> Params(params (string Name, object Value)[] values)
		{
			Dictionary<string, object> parameters = new();
			foreach ((string name, object value) in values)
			{
				parameters[name] = value;
			}
			return parameters;
		}
	}
}
