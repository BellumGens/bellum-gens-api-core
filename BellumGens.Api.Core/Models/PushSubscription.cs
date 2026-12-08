using BellumGens.Api.Core.Localization;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;

namespace BellumGens.Api.Core.Models
{
	public class BellumGensPushSubscription
	{
		public string UserId { get; set; }

		public string Endpoint { get; set; }

		public TimeSpan? ExpirationTime { get; set; }

		public string P256dh { get; set; }

		public string Auth { get; set; }

		/// <summary>The language of the app that subscribed, which the notifications are written in.</summary>
		[MaxLength(10)]
		public string Language { get; set; }

		[ForeignKey("UserId")]
		public virtual ApplicationUser User { get; set; }
	}

	public class BellumGensPushSubscriptionViewModel
	{
		public string Endpoint { get; set; }

		public TimeSpan? ExpirationTime { get; set; }

		public SubKeys Keys { get; set; }

		public class SubKeys
		{
			public string P256dh { get; set; }

			public string Auth { get; set; }
		}
	}

	/// <summary>
	/// A push notification, written in the <c>language</c> of the subscription it goes to (see <see cref="ServerText"/>).
	/// </summary>
	public class BellumGensNotificationWrapper
	{
		public BellumGensNotificationWrapper(TeamInvite invite, string language)
		{
			Notification = Create(language, ServerText.FormatPlain("Push_TeamInvite", language, invite.TeamInfo?.TeamName),
				invite.TeamInfo?.TeamAvatar, invite.TeamId, "viewteam", "Push_ViewTeam");
		}

		public BellumGensNotificationWrapper(TeamInvite invite, NotificationState state, string language)
		{
			if (state == NotificationState.Accepted)
			{
				Notification = Create(language, ServerText.FormatPlain("Push_InviteAccepted", language, invite.InvitedUser?.UserName, invite.TeamInfo?.TeamName),
					invite.InvitedUser?.CSGODetails?.AvatarFull, invite.InvitedUserId, "viewuser", "Push_ViewPlayer");
			}
		}

		public BellumGensNotificationWrapper(TeamApplication application, string language)
		{
			Notification = Create(language, ServerText.FormatPlain("Push_TeamApplication", language, application.User?.UserName, application.Team?.TeamName),
				application.User?.CSGODetails?.AvatarFull, application.ApplicantId, "viewuser", "Push_ViewPlayer");
		}

		public BellumGensNotificationWrapper(TeamApplication application, NotificationState state, string language)
		{
			if (state == NotificationState.Accepted)
			{
				Notification = Create(language, ServerText.FormatPlain("Push_ApplicationAccepted", language, application.Team?.TeamName),
					application.Team?.TeamAvatar, application.TeamId, "viewteam", "Push_ViewTeam");
			}
		}

		public BellumGensNotificationWrapper(StrategyComment comment, string language)
		{
			Notification = Create(language, ServerText.Get("Push_StrategyComments", language),
				comment.UserAvatar, comment.StratId, "viewstrategy", "Push_ViewComments");
		}

		public BellumGensNotificationWrapper(TournamentApplication application, string callbackUrl, string language)
		{
			Notification = Create(language, ServerText.Get("Push_Checkin", language),
				"https://bellumgens.com/assets/login/bge-white-2024.svg", new { callbackUrl }, "checkin", "Push_CheckIn");
		}

		public BellumGensNotification Notification { get; set; }

		public override string ToString()
		{
			return JsonSerializer.Serialize(this);
		}

		private static BellumGensNotification Create(string language, string title, string icon, object data, string action, string actionTitleKey)
		{
			return new BellumGensNotification()
			{
				Title = title,
				Lang = SupportedLanguages.Normalize(language),
				Icon = icon,
				Data = data,
				Renotify = true,
				Actions = new List<BellumGensNotificationAction>()
				{
					new BellumGensNotificationAction()
					{
						Action = action,
						Title = ServerText.Get(actionTitleKey, language)
					}
				}
			};
		}
	}

	public class BellumGensNotification
	{
		public string Title { get; set; }

		public string Dir { get; set; } = "ltr";

		public string Lang { get; set; } = "en";

		public string Badge { get; set; } = "https://bellumgens.com/assets/icons/icon-72x72.png";

		public string Icon { get; set; }

		public string Tag { get; set; }

		public string Image { get; set; } = "https://bellumgens.com/assets/icons/icon-192x192.png";

		public object Data { get; set; }

		public int[] Vibrate { get; set; } = { 200, 100, 200 };

		public bool Renotify { get; set; }

		public bool RequireInteraction { get; set; }

		public List<BellumGensNotificationAction> Actions { get; set; }
	}

	public class BellumGensNotificationAction
	{
		public string Action { get; set; }

		public string Title { get; set; }

		public string Icon { get; set; }
	}
}