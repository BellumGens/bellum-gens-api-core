using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using BellumGens.Api.Controllers;
using BellumGens.Api.Core;
using BellumGens.Api.Core.Localization;
using BellumGens.Api.Core.Models;
using BellumGens.Api.Core.Providers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace BellumGens.Api.Core.Tests
{
	public class TournamentControllerTests
	{
		private readonly Mock<UserManager<ApplicationUser>> _mockUserManager;
		private readonly Mock<RoleManager<IdentityRole>> _mockRoleManager;
		private readonly Mock<SignInManager<ApplicationUser>> _mockSignInManager;
		private readonly Mock<IEmailService> _mockEmailService;
		private readonly AppConfiguration _appConfig;
		private readonly Mock<INotificationService> _mockNotificationService;
		private readonly Mock<ILogger<AccountController>> _mockLogger;

		public TournamentControllerTests()
		{
			_mockUserManager = TestUtils.CreateMockUserManager();
			_mockRoleManager = TestUtils.CreateMockRoleManager();
			_mockSignInManager = TestUtils.CreateMockSignInManager(_mockUserManager);
			_mockEmailService = TestUtils.CreateMockEmailService();
			_appConfig = TestUtils.CreateAppConfiguration();
			_mockNotificationService = TestUtils.CreateMockNotificationService();
			_mockLogger = TestUtils.CreateMockLogger<AccountController>();
		}

		private TournamentController CreateController(BellumGensDbContext dbContext)
		{
			return new TournamentController(
				_appConfig, _mockNotificationService.Object,
				_mockUserManager.Object, _mockRoleManager.Object,
				_mockSignInManager.Object, _mockEmailService.Object, dbContext, _mockLogger.Object);
		}

		[Fact]
		public async Task GetActiveTournament_ReturnsActiveTournament()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			dbContext.Tournaments.Add(new Tournament { Name = "ActiveTourney", Active = true });
			dbContext.Tournaments.Add(new Tournament { Name = "InactiveTourney", Active = false });
			dbContext.SaveChanges();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetActiveTournament();

			var okResult = Assert.IsType<OkObjectResult>(result);
			var tournament = Assert.IsType<Tournament>(okResult.Value);
			Assert.Equal("ActiveTourney", tournament.Name);
			Assert.True(tournament.Active);
		}

		[Fact]
		public async Task Get_ReturnsTournament_ById()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "TestTourney" });
			dbContext.SaveChanges();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.Get(tournamentId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var tournament = Assert.IsType<Tournament>(okResult.Value);
			Assert.Equal("TestTourney", tournament.Name);
		}

		[Fact]
		public async Task GetActiveTournament_ReturnsNull_WhenNoneActive()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			dbContext.Tournaments.Add(new Tournament { Name = "InactiveTourney", Active = false });
			dbContext.SaveChanges();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetActiveTournament();

			var okResult = Assert.IsType<OkObjectResult>(result);
			Assert.Null(okResult.Value);
		}

		[Fact]
		public async Task GetTournaments_ReturnsAllTournaments()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			dbContext.Tournaments.Add(new Tournament { Name = "Tourney1", Active = true });
			dbContext.Tournaments.Add(new Tournament { Name = "Tourney2", Active = false });
			dbContext.Tournaments.Add(new Tournament { Name = "Tourney3", Active = false });
			dbContext.SaveChanges();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetTournaments();

			var okResult = Assert.IsType<OkObjectResult>(result);
			var tournaments = Assert.IsAssignableFrom<List<Tournament>>(okResult.Value);
			Assert.Equal(3, tournaments.Count);
		}

		[Fact]
		public async Task GetTotalRegistrationsCount_ReturnsCountByGame()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "CountTourney", Active = true });
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.CSGO, TeamId = Guid.NewGuid(),
				Email = "a@b.com", UserId = "u1"
			});
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.CSGO, TeamId = Guid.NewGuid(),
				Email = "b@b.com", UserId = "u2"
			});
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "player#1",
				Email = "c@b.com", UserId = "u3"
			});
			dbContext.SaveChanges();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetTotalRegistrationsCount(tournamentId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var counts = Assert.IsAssignableFrom<List<RegistrationCountViewModel>>(okResult.Value);
			Assert.Equal(3, counts.Count);
			Assert.Equal(2, counts.First(c => c.game == Game.CSGO).count);
			Assert.Equal(1, counts.First(c => c.game == Game.StarCraft2).count);
			Assert.Equal(0, counts.First(c => c.game == Game.Dota2).count);
		}

		[Fact]
		public async Task GetCSGORegistrations_ReturnsCSGORegistrations()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			var teamId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "CSGOTourney", Active = true });
			dbContext.CSGOTeams.Add(new CSGOTeam { TeamId = teamId, TeamName = "Team1", CustomUrl = "team-1", SteamGroupId = "sg1" });
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.CSGO, TeamId = teamId,
				Email = "a@b.com", UserId = "u1"
			});
			dbContext.SaveChanges();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetCSGORegistrations(tournamentId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var registrations = Assert.IsAssignableFrom<List<TournamentCSGOParticipant>>(okResult.Value);
			Assert.Single(registrations);
		}

		[Fact]
		public async Task GetSC2Registrations_ReturnsSC2Registrations()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			var userId = "sc2player";
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "SC2Tourney", Active = true });
			dbContext.Users.Add(new ApplicationUser { Id = userId, UserName = "sc2user" });
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "player#1",
				Email = "a@b.com", UserId = userId
			});
			dbContext.SaveChanges();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetSC2sRegistrations(tournamentId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var registrations = Assert.IsAssignableFrom<List<TournamentSC2Participant>>(okResult.Value);
			Assert.Single(registrations);
		}

		[Fact]
		public async Task GetCSGOGroups_ReturnsGroups()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "GroupTourney", Active = true });
			dbContext.TournamentCSGOGroups.Add(new TournamentCSGOGroup
			{
				Name = "Group A", TournamentId = tournamentId
			});
			dbContext.SaveChanges();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetCSGOGroups(tournamentId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var groups = Assert.IsAssignableFrom<List<TournamentCSGOGroup>>(okResult.Value);
			Assert.Single(groups);
			Assert.Equal("Group A", groups[0].Name);
		}

		[Fact]
		public async Task GetSC2Groups_ReturnsGroups()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "SC2GroupTourney", Active = true });
			dbContext.TournamentSC2Groups.Add(new TournamentSC2Group
			{
				Name = "Group B", TournamentId = tournamentId
			});
			dbContext.SaveChanges();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetSC2Groups(tournamentId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var groups = Assert.IsAssignableFrom<List<TournamentSC2Group>>(okResult.Value);
			Assert.Single(groups);
			Assert.Equal("Group B", groups[0].Name);
		}

		[Fact]
		public async Task GetRegistrationForTournament_ReturnsRegistration()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var userId = "user1";
			var user = new ApplicationUser { Id = userId, UserName = "testuser" };
			var tournamentId = Guid.NewGuid();
			dbContext.Users.Add(user);
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "Test" });
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				TournamentId = tournamentId, UserId = userId, Game = Game.CSGO,
				TeamId = Guid.NewGuid(), Email = "a@b.com"
			});
			dbContext.SaveChanges();

			_mockUserManager.Setup(m => m.FindByIdAsync(userId)).ReturnsAsync(user);

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateAuthenticatedUser(userId));

			var result = await controller.GetRegistrationForTournament(tournamentId);

			Assert.NotNull(result);
			Assert.Equal(tournamentId, result.TournamentId);
			Assert.Equal(userId, result.UserId);
		}

		[Fact]
		public async Task GetUserRegistrations_ReturnsUserRegistrations()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var userId = "user1";
			var user = new ApplicationUser { Id = userId, UserName = "testuser" };
			var tournamentId = Guid.NewGuid();
			dbContext.Users.Add(user);
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "Test" });
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				TournamentId = tournamentId, UserId = userId, Game = Game.CSGO,
				TeamId = Guid.NewGuid(), Email = "a@b.com"
			});
			dbContext.SaveChanges();

			_mockUserManager.Setup(m => m.FindByIdAsync(userId)).ReturnsAsync(user);

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateAuthenticatedUser(userId));

			var result = await controller.GetUserRegistrations();

			var okResult = Assert.IsType<OkObjectResult>(result);
			var registrations = Assert.IsAssignableFrom<List<TournamentApplication>>(okResult.Value);
			Assert.Single(registrations);
		}

		[Fact]
		public async Task GetAllApplications_ReturnsAll()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "Test" });
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.CSGO, TeamId = Guid.NewGuid(),
				Email = "a@b.com", UserId = "u1"
			});
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "p#1",
				Email = "b@b.com", UserId = "u2"
			});
			dbContext.SaveChanges();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateAuthenticatedUser("admin1"));

			var result = await controller.GetAllApplications();

			var okResult = Assert.IsType<OkObjectResult>(result);
			var apps = Assert.IsAssignableFrom<List<TournamentApplication>>(okResult.Value);
			Assert.Equal(2, apps.Count);
		}

		[Fact]
		public async Task GetApplications_ReturnsForTournament()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId1 = Guid.NewGuid();
			var tournamentId2 = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId1, Name = "T1" });
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId2, Name = "T2" });
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				TournamentId = tournamentId1, Game = Game.CSGO, TeamId = Guid.NewGuid(),
				Email = "a@b.com", UserId = "u1"
			});
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				TournamentId = tournamentId2, Game = Game.CSGO, TeamId = Guid.NewGuid(),
				Email = "b@b.com", UserId = "u2"
			});
			dbContext.SaveChanges();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateAuthenticatedUser("admin1"));

			var result = await controller.GetApplications(tournamentId1);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var apps = Assert.IsAssignableFrom<List<TournamentApplication>>(okResult.Value);
			Assert.Single(apps);
			Assert.Equal(tournamentId1, apps[0].TournamentId);
		}

		[Fact]
		public async Task CreateTournament_CreatesNew_ReturnsOk()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SetupAuthUser("admin1", "admin");

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateAuthenticatedUser("admin1"));

			var tournament = new TournamentViewModel { Name = "NewTournament", Active = true };
			var result = await controller.CreateTournament(tournament);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var saved = Assert.IsType<Tournament>(okResult.Value);
			Assert.Equal("NewTournament", saved.Name);
			Assert.Equal("admin1", saved.CreatorId);
			Assert.True(saved.Active);
			Assert.Equal(TournamentStatus.InProgress, saved.Status);
			Assert.Single(dbContext.Tournaments);
		}

		[Fact]
		public async Task CreateTournament_UpdatesExisting_ReturnsOk()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "OldName", Active = false });
			dbContext.SaveChanges();
			SetupAuthUser("admin1", "admin");

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateAuthenticatedUser("admin1"));

			var tournament = new TournamentViewModel { ID = tournamentId, Name = "NewName", Active = true };
			var result = await controller.CreateTournament(tournament);

			var okResult = Assert.IsType<OkObjectResult>(result);
			Assert.Single(dbContext.Tournaments);
			var updated = dbContext.Tournaments.Find(tournamentId);
			Assert.Equal("NewName", updated!.Name);
			Assert.True(updated.Active);
		}

		[Fact]
		public async Task CreateTournament_InvalidModel_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateAuthenticatedUser("admin1"));
			controller.ModelState.AddModelError("Name", "Required");

			var tournament = new TournamentViewModel();
			var result = await controller.CreateTournament(tournament);

			var badResult = Assert.IsType<BadRequestObjectResult>(result);
			Assert.Equal("tournament.invalid", TestUtils.ProblemCode(badResult.Value));
		}

		[Fact]
		public async Task DeleteRegistraion_OwnRegistration_ReturnsOk()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var userId = "user1";
			var user = new ApplicationUser { Id = userId, UserName = "testuser" };
			var appId = Guid.NewGuid();
			dbContext.Users.Add(user);
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				Id = appId, TournamentId = Guid.NewGuid(), UserId = userId,
				Game = Game.CSGO, TeamId = Guid.NewGuid(), Email = "a@b.com"
			});
			dbContext.SaveChanges();

			_mockUserManager.Setup(m => m.FindByIdAsync(userId)).ReturnsAsync(user);
			_mockUserManager.Setup(m => m.IsInRoleAsync(user, "admin")).ReturnsAsync(false);

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateAuthenticatedUser(userId));

			var result = await controller.DeleteRegistraion(appId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			Assert.Equal(appId, okResult.Value);
			Assert.Empty(dbContext.TournamentApplications);
		}

		[Fact]
		public async Task DeleteRegistraion_RegistrationInGroup_RemovesGroupParticipant()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var userId = "user1";
			var user = new ApplicationUser { Id = userId, UserName = "testuser" };
			var tournamentId = Guid.NewGuid();
			var appId = Guid.NewGuid();
			var otherAppId = Guid.NewGuid();
			var groupId = Guid.NewGuid();
			dbContext.Users.Add(user);
			dbContext.TournamentApplications.Add(new TournamentApplication { Id = appId, TournamentId = tournamentId, UserId = userId, Email = "a@b.com" });
			dbContext.TournamentApplications.Add(new TournamentApplication { Id = otherAppId, TournamentId = tournamentId, UserId = "user2", Email = "c@d.com" });
			dbContext.TournamentSC2Groups.Add(new TournamentSC2Group { Id = groupId, Name = "Group A", TournamentId = tournamentId });
			dbContext.TournamentGroupParticipants.Add(new TournamentGroupParticipant { TournamentGroupId = groupId, TournamentApplicationId = appId });
			dbContext.TournamentGroupParticipants.Add(new TournamentGroupParticipant { TournamentGroupId = groupId, TournamentApplicationId = otherAppId });
			dbContext.SaveChanges();
			// The database doesn't cascade from a registration to its group participants, so nothing may rely on them being tracked
			dbContext.ChangeTracker.Clear();

			_mockUserManager.Setup(m => m.FindByIdAsync(userId)).ReturnsAsync(user);
			_mockUserManager.Setup(m => m.IsInRoleAsync(user, "admin")).ReturnsAsync(false);

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateAuthenticatedUser(userId));

			var result = await controller.DeleteRegistraion(appId);

			Assert.IsType<OkObjectResult>(result);
			Assert.Equal(otherAppId, Assert.Single(dbContext.TournamentApplications).Id);
			Assert.Equal(otherAppId, Assert.Single(dbContext.TournamentGroupParticipants).TournamentApplicationId);
		}

		[Fact]
		public async Task DeleteRegistraion_NotOwnRegistration_ReturnsNotFound()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var userId = "user1";
			var user = new ApplicationUser { Id = userId, UserName = "testuser" };
			var appId = Guid.NewGuid();
			dbContext.Users.Add(user);
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				Id = appId, TournamentId = Guid.NewGuid(), UserId = "otherUser",
				Game = Game.CSGO, TeamId = Guid.NewGuid(), Email = "a@b.com"
			});
			dbContext.SaveChanges();

			_mockUserManager.Setup(m => m.FindByIdAsync(userId)).ReturnsAsync(user);
			_mockUserManager.Setup(m => m.IsInRoleAsync(user, "admin")).ReturnsAsync(false);

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateAuthenticatedUser(userId));

			var result = await controller.DeleteRegistraion(appId);

			Assert.IsType<NotFoundResult>(result);
		}

		[Fact]
		public async Task GetCSGOMatches_WithTournamentIdFilter()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			var otherTournamentId = Guid.NewGuid();
			var team1Id = Guid.NewGuid();
			var team2Id = Guid.NewGuid();
			var team3Id = Guid.NewGuid();
			var team4Id = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "T1" });
			dbContext.Tournaments.Add(new Tournament { ID = otherTournamentId, Name = "T2" });
			dbContext.CSGOTeams.Add(new CSGOTeam { TeamId = team1Id, TeamName = "A", CustomUrl = "a", SteamGroupId = "s1" });
			dbContext.CSGOTeams.Add(new CSGOTeam { TeamId = team2Id, TeamName = "B", CustomUrl = "b", SteamGroupId = "s2" });
			dbContext.CSGOTeams.Add(new CSGOTeam { TeamId = team3Id, TeamName = "C", CustomUrl = "c", SteamGroupId = "s3" });
			dbContext.CSGOTeams.Add(new CSGOTeam { TeamId = team4Id, TeamName = "D", CustomUrl = "d", SteamGroupId = "s4" });
			dbContext.TournamentCSGOMatches.Add(new TournamentCSGOMatch
			{
				TournamentId = tournamentId, Team1Id = team1Id, Team2Id = team2Id
			});
			dbContext.TournamentCSGOMatches.Add(new TournamentCSGOMatch
			{
				TournamentId = otherTournamentId, Team1Id = team3Id, Team2Id = team4Id
			});
			dbContext.SaveChanges();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetCSGOMatches(tournamentId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var matches = Assert.IsAssignableFrom<List<TournamentCSGOMatch>>(okResult.Value);
			Assert.Single(matches);
		}

		[Fact]
		public async Task GetCSGOMatch_Found_ReturnsOk()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var matchId = Guid.NewGuid();
			dbContext.TournamentCSGOMatches.Add(new TournamentCSGOMatch
			{
				Id = matchId, Team1Id = Guid.NewGuid(), Team2Id = Guid.NewGuid()
			});
			dbContext.SaveChanges();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetCSGOMatch(matchId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var match = Assert.IsType<TournamentCSGOMatch>(okResult.Value);
			Assert.Equal(matchId, match.Id);
		}

		[Fact]
		public async Task GetCSGOMatch_NotFound_ReturnsNotFound()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetCSGOMatch(Guid.NewGuid());

			Assert.IsType<NotFoundResult>(result);
		}

		[Fact]
		public async Task GetSC2Matches_WithTournamentIdFilter()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			var otherTournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "T1" });
			dbContext.Tournaments.Add(new Tournament { ID = otherTournamentId, Name = "T2" });
			dbContext.TournamentSC2Matches.Add(new TournamentSC2Match
			{
				TournamentId = tournamentId, Player1Id = "p1", Player2Id = "p2"
			});
			dbContext.TournamentSC2Matches.Add(new TournamentSC2Match
			{
				TournamentId = otherTournamentId, Player1Id = "p3", Player2Id = "p4"
			});
			dbContext.SaveChanges();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetSC2Matches(tournamentId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var matches = Assert.IsAssignableFrom<List<TournamentSC2Match>>(okResult.Value);
			Assert.Single(matches);
		}

		[Fact]
		public async Task GetSC2Match_Found_ReturnsOk()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var matchId = Guid.NewGuid();
			dbContext.TournamentSC2Matches.Add(new TournamentSC2Match
			{
				Id = matchId, Player1Id = "p1", Player2Id = "p2"
			});
			dbContext.SaveChanges();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetSC2Match(matchId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var match = Assert.IsType<TournamentSC2Match>(okResult.Value);
			Assert.Equal(matchId, match.Id);
		}

		[Fact]
		public async Task GetSC2Match_NotFound_ReturnsNotFound()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetSC2Match(Guid.NewGuid());

			Assert.IsType<NotFoundResult>(result);
		}

		[Fact]
		public async Task WeeklyCheckin_ValidHash_Redirect()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var appId = Guid.NewGuid();
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				Id = appId, TournamentId = Guid.NewGuid(), UserId = "u1",
				Game = Game.CSGO, TeamId = Guid.NewGuid(), Email = "a@b.com",
				Hash = "abc12345", State = TournamentApplicationState.Pending
			});
			dbContext.SaveChanges();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.WeeklyCheckin(appId, "abc12345");

			var redirectResult = Assert.IsType<RedirectResult>(result);
			Assert.EndsWith("?message=tournament.checkedIn", redirectResult.Url);
			var updated = dbContext.TournamentApplications.Find(appId);
			Assert.Equal(TournamentApplicationState.Confirmed, updated!.State);
		}

		[Fact]
		public async Task WeeklyCheckin_InvalidHash_ReturnsNotFound()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var appId = Guid.NewGuid();
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				Id = appId, TournamentId = Guid.NewGuid(), UserId = "u1",
				Game = Game.CSGO, TeamId = Guid.NewGuid(), Email = "a@b.com",
				Hash = "abc12345", State = TournamentApplicationState.Pending
			});
			dbContext.SaveChanges();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.WeeklyCheckin(appId, "wronghash");

			Assert.IsType<NotFoundResult>(result);
		}

		[Fact]
		public async Task ConfirmRegistration_Found_ReturnsOk()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var appId = Guid.NewGuid();
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				Id = appId, TournamentId = Guid.NewGuid(), UserId = "u1",
				Game = Game.CSGO, TeamId = Guid.NewGuid(), Email = "a@b.com",
				State = TournamentApplicationState.Pending
			});
			dbContext.SaveChanges();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateAuthenticatedUser("admin1"));

			var updatedApp = new TournamentApplication
			{
				Id = appId, TournamentId = Guid.NewGuid(), UserId = "u1",
				Game = Game.CSGO, TeamId = Guid.NewGuid(), Email = "a@b.com",
				State = TournamentApplicationState.Confirmed
			};
			var result = await controller.ConfirmRegistration(appId, updatedApp);

			var okResult = Assert.IsType<OkObjectResult>(result);
		}

		[Fact]
		public async Task ConfirmRegistration_NotFound_ReturnsNotFound()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateAuthenticatedUser("admin1"));

			var updatedApp = new TournamentApplication
			{
				TournamentId = Guid.NewGuid(), UserId = "u1",
				Game = Game.CSGO, TeamId = Guid.NewGuid(), Email = "a@b.com"
			};
			var result = await controller.ConfirmRegistration(Guid.NewGuid(), updatedApp);

			Assert.IsType<NotFoundResult>(result);
		}

		[Fact]
		public async Task DeleteGroup_CSGOGroupFound_ReturnsOk()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var groupId = Guid.NewGuid();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "Test" });
			dbContext.TournamentCSGOGroups.Add(new TournamentCSGOGroup
			{
				Id = groupId, Name = "Group A", TournamentId = tournamentId
			});
			dbContext.SaveChanges();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateAuthenticatedUser("admin1"));

			var result = await controller.DeleteGroup(groupId);

			Assert.IsType<OkResult>(result);
			Assert.Empty(dbContext.TournamentCSGOGroups);
		}

		[Fact]
		public async Task DeleteGroup_WithParticipants_RemovesParticipantsButKeepsRegistrations()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var groupId = Guid.NewGuid();
			var otherGroupId = Guid.NewGuid();
			var tournamentId = Guid.NewGuid();
			var appId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "Test" });
			dbContext.TournamentApplications.Add(new TournamentApplication { Id = appId, TournamentId = tournamentId, UserId = "p1", Email = "a@b.com" });
			dbContext.TournamentCSGOGroups.Add(new TournamentCSGOGroup { Id = groupId, Name = "Group A", TournamentId = tournamentId });
			dbContext.TournamentCSGOGroups.Add(new TournamentCSGOGroup { Id = otherGroupId, Name = "Group B", TournamentId = tournamentId });
			dbContext.TournamentGroupParticipants.Add(new TournamentGroupParticipant { TournamentGroupId = groupId, TournamentApplicationId = appId });
			dbContext.TournamentGroupParticipants.Add(new TournamentGroupParticipant { TournamentGroupId = otherGroupId, TournamentApplicationId = appId });
			dbContext.SaveChanges();
			dbContext.ChangeTracker.Clear();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateAuthenticatedUser("admin1"));

			var result = await controller.DeleteGroup(groupId);

			Assert.IsType<OkResult>(result);
			Assert.Equal(otherGroupId, Assert.Single(dbContext.TournamentGroupParticipants).TournamentGroupId);
			Assert.Single(dbContext.TournamentApplications);
		}

		[Fact]
		public async Task DeleteGroup_NotFound_ReturnsNotFound()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();

			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateAuthenticatedUser("admin1"));

			var result = await controller.DeleteGroup(Guid.NewGuid());

			Assert.IsType<NotFoundResult>(result);
		}

		private const string NoSendEmail = "player@example.com";

		private ApplicationUser SetupAuthUser(string userId, params string[] roles)
		{
			var user = new ApplicationUser { Id = userId, UserName = userId };
			_mockUserManager.Setup(m => m.FindByIdAsync(userId)).ReturnsAsync(user);
			_mockUserManager.Setup(m => m.IsInRoleAsync(user, It.IsAny<string>()))
				.ReturnsAsync((ApplicationUser _, string role) => roles.Contains(role));
			return user;
		}

		private TournamentController CreateAuthenticatedController(BellumGensDbContext dbContext, string userId)
		{
			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateAuthenticatedUser(userId));
			return controller;
		}

		#region Authorization attributes

		[Theory]
		[InlineData(nameof(TournamentController.SubmitCSGOMatch))]
		[InlineData(nameof(TournamentController.DeleteCSGOMatch))]
		[InlineData(nameof(TournamentController.SubmitCSGOMatchMap))]
		[InlineData(nameof(TournamentController.DeleteCSGOMatchMap))]
		[InlineData(nameof(TournamentController.SubmitSC2Match))]
		[InlineData(nameof(TournamentController.DeleteSC2Match))]
		[InlineData(nameof(TournamentController.SubmitSC2MatchMap))]
		[InlineData(nameof(TournamentController.DeleteSC2MatchMap))]
		[InlineData(nameof(TournamentController.SubmitCSGOGroup))]
		[InlineData(nameof(TournamentController.SubmitSC2Group))]
		[InlineData(nameof(TournamentController.DeleteGroup))]
		[InlineData(nameof(TournamentController.AddToGroup))]
		[InlineData(nameof(TournamentController.RemoveFromGroup))]
		[InlineData(nameof(TournamentController.SubmitParticipantPoints))]
		[InlineData(nameof(TournamentController.ResetRegistrationsState))]
		public void EventAdminEndpoints_RequireAdminOrEventAdminRole(string methodName)
		{
			var method = typeof(TournamentController).GetMethod(methodName);

			Assert.NotNull(method);
			var authorize = Assert.Single(method!.GetCustomAttributes(typeof(AuthorizeAttribute), false).Cast<AuthorizeAttribute>());
			Assert.Equal(new[] { "admin", "event-admin" }, authorize.Roles!.Split(',').Select(r => r.Trim()).ToArray());
			Assert.Empty(method.GetCustomAttributes(typeof(AllowAnonymousAttribute), false));
		}

		[Fact]
		public void SendCheckinEmails_RequiresAdminRoleOnly()
		{
			var method = typeof(TournamentController).GetMethod(nameof(TournamentController.SendCheckinEmails));

			var authorize = Assert.Single(method!.GetCustomAttributes(typeof(AuthorizeAttribute), false).Cast<AuthorizeAttribute>());
			Assert.Equal("admin", authorize.Roles);
			Assert.Empty(method.GetCustomAttributes(typeof(AllowAnonymousAttribute), false));
		}

		[Theory]
		[InlineData(nameof(TournamentController.Register))]
		[InlineData(nameof(TournamentController.RegisterForBGE))]
		public void RegistrationEndpoints_RequireAuthenticatedUser(string methodName)
		{
			Assert.NotEmpty(typeof(TournamentController).GetCustomAttributes(typeof(AuthorizeAttribute), false));
			var method = typeof(TournamentController).GetMethod(methodName);

			Assert.NotNull(method);
			Assert.Empty(method!.GetCustomAttributes(typeof(AllowAnonymousAttribute), false));
		}

		#endregion

		#region Register

		[Fact]
		public async Task Register_InvalidModel_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");
			controller.ModelState.AddModelError("Email", "Invalid");

			var result = await controller.Register(new TournamentApplication
			{
				TournamentId = Guid.NewGuid(), Game = Game.CSGO, TeamId = Guid.NewGuid(), Email = NoSendEmail
			});

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentApplications);
		}

		[Fact]
		public async Task Register_SC2_MissingBattleNetId_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.Register(new TournamentApplication
			{
				TournamentId = Guid.NewGuid(), Game = Game.StarCraft2, CompanyId = "Acme", Email = NoSendEmail
			});

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentApplications);
			Assert.Empty(dbContext.Companies);
		}

		[Fact]
		public async Task Register_SC2_DuplicateBattleNetIdInSameTournament_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "player#1",
				Email = "a@b.com", UserId = "other"
			});
			dbContext.SaveChanges();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.Register(new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "player#1",
				CompanyId = "Acme", Email = NoSendEmail
			});

			var badResult = Assert.IsType<BadRequestObjectResult>(result);
			var problem = Assert.IsType<ApiProblemDetails>(badResult.Value);
			Assert.Equal("tournament.battleTagAlreadyRegistered", problem.Code);
			Assert.Equal("player#1", problem.Params!["battleTag"]);
			Assert.Single(dbContext.TournamentApplications);
		}

		[Fact]
		public async Task Register_SC2_Success_SavesApplicationAndSetsUserBattleNetId()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "EBL", Active = true });
			// Same BattleNetId in a different tournament must not block registration
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				TournamentId = Guid.NewGuid(), Game = Game.StarCraft2, BattleNetId = "player#1",
				Email = "a@b.com", UserId = "other"
			});
			dbContext.SaveChanges();
			var user = SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var application = new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "player#1",
				CompanyId = "Acme", Email = NoSendEmail
			};
			var result = await controller.Register(application);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var saved = Assert.IsType<TournamentApplication>(okResult.Value);
			Assert.Equal("user1", saved.UserId);
			Assert.Equal(8, saved.Hash.Length);
			Assert.Equal("player#1", user.BattleNetId);
			Assert.Equal(2, dbContext.TournamentApplications.Count());
			var persisted = dbContext.TournamentApplications.Single(a => a.TournamentId == tournamentId);
			Assert.Equal("user1", persisted.UserId);
			Assert.Equal(TournamentApplicationState.Pending, persisted.State);
			Assert.NotNull(dbContext.Companies.Find("Acme"));
		}

		[Fact]
		public async Task Register_SC2_DoesNotOverwriteExistingUserBattleNetId()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var user = SetupAuthUser("user1");
			user.BattleNetId = "original#1";
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.Register(new TournamentApplication
			{
				TournamentId = Guid.NewGuid(), Game = Game.StarCraft2, BattleNetId = "smurf#2",
				CompanyId = "Acme", Email = NoSendEmail
			});

			Assert.IsType<OkObjectResult>(result);
			Assert.Equal("original#1", user.BattleNetId);
		}

		[Fact]
		public async Task Register_CSGO_EmptyTeamId_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.Register(new TournamentApplication
			{
				TournamentId = Guid.NewGuid(), Game = Game.CSGO, TeamId = Guid.Empty,
				CompanyId = "Acme", Email = NoSendEmail
			});

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentApplications);
		}

		[Fact]
		public async Task Register_CSGO_DuplicateTeamInSameTournament_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			var teamId = Guid.NewGuid();
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.CSGO, TeamId = teamId,
				Email = "a@b.com", UserId = "other"
			});
			dbContext.SaveChanges();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.Register(new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.CSGO, TeamId = teamId,
				CompanyId = "Acme", Email = NoSendEmail
			});

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Single(dbContext.TournamentApplications);
		}

		[Fact]
		public async Task Register_CSGO_Success_ExistingCompanyNotDuplicated()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			var teamId = Guid.NewGuid();
			dbContext.Companies.Add(new Company { Name = "Acme" });
			dbContext.CSGOTeams.Add(new CSGOTeam { TeamId = teamId, TeamName = "CS Team", CustomUrl = "cs-team" });
			dbContext.TeamMembers.Add(new TeamMember { TeamId = teamId, UserId = "user1", IsActive = true, IsAdmin = true });
			dbContext.SaveChanges();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.Register(new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.CSGO, TeamId = teamId,
				CompanyId = "Acme", Email = NoSendEmail
			});

			var okResult = Assert.IsType<OkObjectResult>(result);
			var saved = Assert.IsType<TournamentApplication>(okResult.Value);
			Assert.Equal("user1", saved.UserId);
			Assert.False(string.IsNullOrEmpty(saved.Hash));
			var persisted = Assert.Single(dbContext.TournamentApplications);
			Assert.Equal(teamId, persisted.TeamId);
			Assert.Single(dbContext.Companies);
		}

		[Fact]
		public async Task Register_KeepsProvidedHash()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var teamId = Guid.NewGuid();
			dbContext.CSGOTeams.Add(new CSGOTeam { TeamId = teamId, TeamName = "CS Team", CustomUrl = "cs-team" });
			dbContext.TeamMembers.Add(new TeamMember { TeamId = teamId, UserId = "user1", IsActive = true, IsAdmin = true });
			dbContext.SaveChanges();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.Register(new TournamentApplication
			{
				TournamentId = Guid.NewGuid(), Game = Game.CSGO, TeamId = teamId,
				CompanyId = "Acme", Email = NoSendEmail, Hash = "fixedhsh"
			});

			Assert.IsType<OkObjectResult>(result);
			Assert.Equal("fixedhsh", Assert.Single(dbContext.TournamentApplications).Hash);
		}

		#endregion

		#region RegisterForBGE

		[Fact]
		public async Task RegisterForBGE_InvalidModel_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");
			controller.ModelState.AddModelError("Email", "Invalid");

			var result = await controller.RegisterForBGE(null, new TournamentApplication
			{
				TournamentId = Guid.NewGuid(), Game = Game.StarCraft2, Email = NoSendEmail
			});

			var badResult = Assert.IsType<BadRequestObjectResult>(result);
			Assert.Equal("validationFailed", TestUtils.ProblemCode(badResult.Value));
			Assert.Empty(dbContext.TournamentApplications);
		}

		[Fact]
		public async Task RegisterForBGE_NewRegistration_SavesApplicationAndCompany()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "BGE Weekly", Active = true });
			dbContext.SaveChanges();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.RegisterForBGE(null, new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "player#1",
				CompanyId = "Acme", Email = NoSendEmail
			});

			var okResult = Assert.IsType<OkObjectResult>(result);
			var saved = Assert.IsType<TournamentApplication>(okResult.Value);
			Assert.Equal("user1", saved.UserId);
			Assert.Equal(8, saved.Hash.Length);
			var persisted = Assert.Single(dbContext.TournamentApplications);
			Assert.Equal(tournamentId, persisted.TournamentId);
			Assert.Equal("user1", persisted.UserId);
			Assert.NotNull(dbContext.Companies.Find("Acme"));
		}

		[Fact]
		public async Task RegisterForBGE_NewRegistration_WithoutCompany_DoesNotCreateCompany()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "BGE Weekly", Active = true });
			dbContext.SaveChanges();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.RegisterForBGE(null, new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "player#1",
				CompanyId = null, Email = NoSendEmail
			});

			Assert.IsType<OkObjectResult>(result);
			Assert.Single(dbContext.TournamentApplications);
			Assert.Empty(dbContext.Companies);
		}

		[Fact]
		public async Task RegisterForBGE_WithTournamentId_UpdatesExistingApplication()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			var appId = Guid.NewGuid();
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				Id = appId, TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "old#1",
				Email = "a@b.com", UserId = "user1", Hash = "abc12345"
			});
			dbContext.SaveChanges();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.RegisterForBGE(tournamentId, new TournamentApplication
			{
				Id = appId, TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "new#2",
				Email = "a@b.com", UserId = "user1", Hash = "abc12345", Discord = "disc#1"
			});

			Assert.IsType<OkObjectResult>(result);
			var persisted = Assert.Single(dbContext.TournamentApplications);
			Assert.Equal("new#2", persisted.BattleNetId);
			Assert.Equal("disc#1", persisted.Discord);
		}

		[Fact]
		public async Task RegisterForBGE_WithTournamentId_ApplicationNotFound_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.RegisterForBGE(Guid.NewGuid(), new TournamentApplication
			{
				Id = Guid.NewGuid(), TournamentId = Guid.NewGuid(), Game = Game.StarCraft2,
				Email = NoSendEmail, UserId = "user1"
			});

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentApplications);
		}

		#endregion

		#region ResetRegistrationsState / SendCheckinEmails / WeeklyCheckin

		[Fact]
		public async Task ResetRegistrationsState_ResetsNonBannedApplicationsInTournament()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			var otherTournamentId = Guid.NewGuid();
			var confirmedId = Guid.NewGuid();
			var pendingId = Guid.NewGuid();
			var bannedId = Guid.NewGuid();
			var otherId = Guid.NewGuid();
			dbContext.TournamentApplications.AddRange(
				new TournamentApplication { Id = confirmedId, TournamentId = tournamentId, UserId = "u1", Email = "a@b.com", State = TournamentApplicationState.Confirmed },
				new TournamentApplication { Id = pendingId, TournamentId = tournamentId, UserId = "u2", Email = "a@b.com", State = TournamentApplicationState.Pending },
				new TournamentApplication { Id = bannedId, TournamentId = tournamentId, UserId = "u3", Email = "a@b.com", State = TournamentApplicationState.Banned },
				new TournamentApplication { Id = otherId, TournamentId = otherTournamentId, UserId = "u4", Email = "a@b.com", State = TournamentApplicationState.Confirmed });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.ResetRegistrationsState(tournamentId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var message = Assert.IsType<ApiMessage>(okResult.Value);
			Assert.Equal("tournament.registrationsReset", message.Code);
			Assert.Equal(2, message.Params!["count"]);
			Assert.Equal(TournamentApplicationState.Pending, dbContext.TournamentApplications.Find(confirmedId)!.State);
			Assert.Equal(TournamentApplicationState.Pending, dbContext.TournamentApplications.Find(pendingId)!.State);
			Assert.Equal(TournamentApplicationState.Banned, dbContext.TournamentApplications.Find(bannedId)!.State);
			Assert.Equal(TournamentApplicationState.Confirmed, dbContext.TournamentApplications.Find(otherId)!.State);
		}

		[Fact]
		public async Task SendCheckinEmails_BuildsCheckinLinkForEachNonBannedApplication()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "BGE Weekly" });
			dbContext.TournamentApplications.AddRange(
				new TournamentApplication { TournamentId = tournamentId, UserId = "u1", Email = NoSendEmail, Hash = "hash0001", State = TournamentApplicationState.Pending },
				new TournamentApplication { TournamentId = tournamentId, UserId = "u2", Email = NoSendEmail, Hash = "hash0002", State = TournamentApplicationState.Confirmed },
				new TournamentApplication { TournamentId = tournamentId, UserId = "u3", Email = NoSendEmail, Hash = "hash0003", State = TournamentApplicationState.Banned },
				new TournamentApplication { TournamentId = Guid.NewGuid(), UserId = "u4", Email = NoSendEmail, Hash = "hash0004" });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");
			var mockUrl = new Mock<IUrlHelper>();
			mockUrl.SetupGet(u => u.ActionContext).Returns(controller.ControllerContext);
			mockUrl.Setup(u => u.Action(It.IsAny<UrlActionContext>())).Returns("https://test/api/tournament/checkin");
			controller.Url = mockUrl.Object;

			var result = await controller.SendCheckinEmails(tournamentId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var message = Assert.IsType<ApiMessage>(okResult.Value);
			Assert.Equal("tournament.checkinEmailsSent", message.Code);
			Assert.Equal(2, message.Params!["count"]);
			mockUrl.Verify(u => u.Action(It.Is<UrlActionContext>(c => c.Action == "WeeklyCheckin" && c.Controller == "Tournament")), Times.Exactly(2));
		}

		[Fact]
		public async Task WeeklyCheckin_Owner_ConfirmsApplication()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var appId = Guid.NewGuid();
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				Id = appId, TournamentId = Guid.NewGuid(), UserId = "user1", Email = "a@b.com",
				State = TournamentApplicationState.Pending
			});
			dbContext.SaveChanges();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.WeeklyCheckin(appId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			Assert.Equal(appId, Assert.IsType<TournamentApplication>(okResult.Value).Id);
			Assert.Equal(TournamentApplicationState.Confirmed, dbContext.TournamentApplications.Find(appId)!.State);
		}

		[Fact]
		public async Task WeeklyCheckin_AdminForOtherUser_ConfirmsApplication()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var appId = Guid.NewGuid();
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				Id = appId, TournamentId = Guid.NewGuid(), UserId = "player", Email = "a@b.com",
				State = TournamentApplicationState.Pending
			});
			dbContext.SaveChanges();
			SetupAuthUser("admin1", "admin");
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.WeeklyCheckin(appId);

			Assert.IsType<OkObjectResult>(result);
			Assert.Equal(TournamentApplicationState.Confirmed, dbContext.TournamentApplications.Find(appId)!.State);
		}

		[Fact]
		public async Task WeeklyCheckin_NonOwnerNonAdmin_ReturnsNotFound()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var appId = Guid.NewGuid();
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				Id = appId, TournamentId = Guid.NewGuid(), UserId = "player", Email = "a@b.com",
				State = TournamentApplicationState.Pending
			});
			dbContext.SaveChanges();
			SetupAuthUser("user1", "event-admin");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.WeeklyCheckin(appId);

			Assert.IsType<NotFoundResult>(result);
			Assert.Equal(TournamentApplicationState.Pending, dbContext.TournamentApplications.Find(appId)!.State);
		}

		[Fact]
		public async Task WeeklyCheckin_BannedApplication_ReturnsNotFound()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var appId = Guid.NewGuid();
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				Id = appId, TournamentId = Guid.NewGuid(), UserId = "user1", Email = "a@b.com",
				State = TournamentApplicationState.Banned
			});
			dbContext.SaveChanges();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.WeeklyCheckin(appId);

			Assert.IsType<NotFoundResult>(result);
			Assert.Equal(TournamentApplicationState.Banned, dbContext.TournamentApplications.Find(appId)!.State);
		}

		#endregion

		#region Groups

		[Fact]
		public async Task SubmitCSGOGroup_New_AssignsActiveTournamentAndSaves()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var activeId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = Guid.NewGuid(), Name = "Old", Active = false });
			dbContext.Tournaments.Add(new Tournament { ID = activeId, Name = "Current", Active = true });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitCSGOGroup(null, new TournamentCSGOGroup { Name = "Group A" });

			var okResult = Assert.IsType<OkObjectResult>(result);
			Assert.Equal(activeId, Assert.IsType<TournamentCSGOGroup>(okResult.Value).TournamentId);
			var persisted = Assert.Single(dbContext.TournamentCSGOGroups);
			Assert.Equal("Group A", persisted.Name);
			Assert.Equal(activeId, persisted.TournamentId);
		}

		[Fact]
		public async Task SubmitCSGOGroup_Existing_UpdatesGroup()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var groupId = Guid.NewGuid();
			var tournamentId = Guid.NewGuid();
			dbContext.TournamentCSGOGroups.Add(new TournamentCSGOGroup { Id = groupId, Name = "Old", TournamentId = tournamentId });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitCSGOGroup(groupId, new TournamentCSGOGroup { Id = groupId, Name = "Renamed", TournamentId = tournamentId });

			Assert.IsType<OkObjectResult>(result);
			var persisted = Assert.Single(dbContext.TournamentCSGOGroups);
			Assert.Equal("Renamed", persisted.Name);
		}

		[Fact]
		public async Task SubmitSC2Group_New_AssignsActiveTournamentAndSaves()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var activeId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = activeId, Name = "Current", Active = true });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitSC2Group(null, new TournamentSC2Group { Name = "Group B" });

			Assert.IsType<OkObjectResult>(result);
			var persisted = Assert.Single(dbContext.TournamentSC2Groups);
			Assert.Equal("Group B", persisted.Name);
			Assert.Equal(activeId, persisted.TournamentId);
			Assert.Empty(dbContext.TournamentCSGOGroups);
		}

		[Fact]
		public async Task SubmitSC2Group_Existing_UpdatesGroup()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var groupId = Guid.NewGuid();
			var tournamentId = Guid.NewGuid();
			dbContext.TournamentSC2Groups.Add(new TournamentSC2Group { Id = groupId, Name = "Old", TournamentId = tournamentId });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitSC2Group(groupId, new TournamentSC2Group { Id = groupId, Name = "Renamed", TournamentId = tournamentId });

			Assert.IsType<OkObjectResult>(result);
			var persisted = Assert.Single(dbContext.TournamentSC2Groups);
			Assert.Equal("Renamed", persisted.Name);
		}

		[Fact]
		public async Task DeleteGroup_SC2GroupFound_ReturnsOk()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var groupId = Guid.NewGuid();
			var csgoGroupId = Guid.NewGuid();
			var tournamentId = Guid.NewGuid();
			dbContext.TournamentSC2Groups.Add(new TournamentSC2Group { Id = groupId, Name = "SC2 Group", TournamentId = tournamentId });
			dbContext.TournamentCSGOGroups.Add(new TournamentCSGOGroup { Id = csgoGroupId, Name = "CSGO Group", TournamentId = tournamentId });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.DeleteGroup(groupId);

			Assert.IsType<OkResult>(result);
			Assert.Empty(dbContext.TournamentSC2Groups);
			Assert.Single(dbContext.TournamentCSGOGroups);
		}

		[Fact]
		public async Task AddToGroup_CSGOGroup_AddsParticipant()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var groupId = Guid.NewGuid();
			var appId = Guid.NewGuid();
			dbContext.TournamentCSGOGroups.Add(new TournamentCSGOGroup { Id = groupId, Name = "A", TournamentId = Guid.NewGuid() });
			dbContext.TournamentApplications.Add(new TournamentApplication { Id = appId, TournamentId = Guid.NewGuid(), UserId = "u1", Email = "a@b.com" });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.AddToGroup(groupId, new TournamentApplication { Id = appId });

			Assert.IsType<OkResult>(result);
			var participant = Assert.Single(dbContext.TournamentGroupParticipants);
			Assert.Equal(groupId, participant.TournamentGroupId);
			Assert.Equal(appId, participant.TournamentApplicationId);
			Assert.Equal(0, participant.Points);
		}

		[Fact]
		public async Task AddToGroup_SC2Group_AddsParticipant()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var groupId = Guid.NewGuid();
			var appId = Guid.NewGuid();
			dbContext.TournamentSC2Groups.Add(new TournamentSC2Group { Id = groupId, Name = "B", TournamentId = Guid.NewGuid() });
			dbContext.TournamentApplications.Add(new TournamentApplication { Id = appId, TournamentId = Guid.NewGuid(), UserId = "u1", Email = "a@b.com" });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.AddToGroup(groupId, new TournamentApplication { Id = appId });

			Assert.IsType<OkResult>(result);
			var participant = Assert.Single(dbContext.TournamentGroupParticipants);
			Assert.Equal(groupId, participant.TournamentGroupId);
			Assert.Equal(appId, participant.TournamentApplicationId);
		}

		[Fact]
		public async Task AddToGroup_GroupNotFound_ReturnsNotFound()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.AddToGroup(Guid.NewGuid(), new TournamentApplication { Id = Guid.NewGuid() });

			Assert.IsType<NotFoundResult>(result);
			Assert.Empty(dbContext.TournamentGroupParticipants);
		}

		[Fact]
		public async Task RemoveFromGroup_Found_RemovesParticipant()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var groupId = Guid.NewGuid();
			var appId = Guid.NewGuid();
			var otherAppId = Guid.NewGuid();
			dbContext.TournamentGroupParticipants.Add(new TournamentGroupParticipant { TournamentGroupId = groupId, TournamentApplicationId = appId });
			dbContext.TournamentGroupParticipants.Add(new TournamentGroupParticipant { TournamentGroupId = groupId, TournamentApplicationId = otherAppId });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.RemoveFromGroup(appId, groupId);

			Assert.IsType<OkResult>(result);
			var remaining = Assert.Single(dbContext.TournamentGroupParticipants);
			Assert.Equal(otherAppId, remaining.TournamentApplicationId);
		}

		[Fact]
		public async Task RemoveFromGroup_NotFound_ReturnsNotFound()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var groupId = Guid.NewGuid();
			var appId = Guid.NewGuid();
			dbContext.TournamentGroupParticipants.Add(new TournamentGroupParticipant { TournamentGroupId = groupId, TournamentApplicationId = appId });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			// Arguments swapped: key order must matter
			var result = await controller.RemoveFromGroup(groupId, appId);

			Assert.IsType<NotFoundResult>(result);
			Assert.Single(dbContext.TournamentGroupParticipants);
		}

		[Fact]
		public async Task SubmitParticipantPoints_Found_UpdatesPoints()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var groupId = Guid.NewGuid();
			var appId = Guid.NewGuid();
			dbContext.TournamentGroupParticipants.Add(new TournamentGroupParticipant { TournamentGroupId = groupId, TournamentApplicationId = appId, Points = 1 });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitParticipantPoints(appId, groupId, new TournamentGroupParticipant { Points = 7 });

			Assert.IsType<OkResult>(result);
			Assert.Equal(7, dbContext.TournamentGroupParticipants.Find(groupId, appId)!.Points);
		}

		[Fact]
		public async Task SubmitParticipantPoints_NotFound_ReturnsNotFound()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitParticipantPoints(Guid.NewGuid(), Guid.NewGuid(), new TournamentGroupParticipant { Points = 7 });

			Assert.IsType<NotFoundResult>(result);
			Assert.Empty(dbContext.TournamentGroupParticipants);
		}

		#endregion

		#region CS:GO matches

		[Fact]
		public async Task SubmitCSGOMatch_New_SavesMatchWithMapsAndLoadsTeams()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var team1Id = Guid.NewGuid();
			var team2Id = Guid.NewGuid();
			dbContext.CSGOTeams.Add(new CSGOTeam { TeamId = team1Id, TeamName = "Alpha", CustomUrl = "alpha", SteamGroupId = "s1" });
			dbContext.CSGOTeams.Add(new CSGOTeam { TeamId = team2Id, TeamName = "Beta", CustomUrl = "beta", SteamGroupId = "s2" });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var match = new TournamentCSGOMatch { Team1Id = team1Id, Team2Id = team2Id, Team1Points = 2, Team2Points = 1 };
			match.Maps.Add(new CSGOMatchMap { Map = CSGOMap.Dust2, Team1Score = 16, Team2Score = 10 });
			match.Maps.Add(new CSGOMatchMap { Map = CSGOMap.Inferno, Team1Score = 12, Team2Score = 16 });
			var result = await controller.SubmitCSGOMatch(null, match);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var returned = Assert.IsType<TournamentCSGOMatch>(okResult.Value);
			Assert.Equal("Alpha", returned.Team1!.TeamName);
			Assert.Equal("Beta", returned.Team2!.TeamName);
			Assert.Equal(team1Id, returned.WinnerTeamId);
			var persisted = Assert.Single(dbContext.TournamentCSGOMatches);
			Assert.NotEqual(Guid.Empty, persisted.Id);
			Assert.Equal(2, dbContext.CSGOMatchMaps.Count());
			Assert.All(dbContext.CSGOMatchMaps, m => Assert.Equal(persisted.Id, m.CsgoMatchId));
		}

		[Fact]
		public async Task SubmitCSGOMatch_Existing_UpdatesMatchAndMaps()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var matchId = Guid.NewGuid();
			var mapId = Guid.NewGuid();
			var team1Id = Guid.NewGuid();
			var team2Id = Guid.NewGuid();
			dbContext.TournamentCSGOMatches.Add(new TournamentCSGOMatch { Id = matchId, Team1Id = team1Id, Team2Id = team2Id });
			dbContext.CSGOMatchMaps.Add(new CSGOMatchMap { Id = mapId, CsgoMatchId = matchId, Map = CSGOMap.Mirage });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var update = new TournamentCSGOMatch
			{
				Id = matchId, Team1Id = team1Id, Team2Id = team2Id, Team1Points = 0, Team2Points = 2,
				DemoLink = "https://demo"
			};
			update.Maps.Add(new CSGOMatchMap { Id = mapId, CsgoMatchId = matchId, Map = CSGOMap.Mirage, Team1Score = 5, Team2Score = 16 });
			update.Maps.Add(new CSGOMatchMap { CsgoMatchId = matchId, Map = CSGOMap.Nuke, Team1Score = 8, Team2Score = 16 });
			var result = await controller.SubmitCSGOMatch(matchId, update);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var returned = Assert.IsType<TournamentCSGOMatch>(okResult.Value);
			Assert.Equal(matchId, returned.Id);
			var persisted = Assert.Single(dbContext.TournamentCSGOMatches);
			Assert.Equal(2, persisted.Team2Points);
			Assert.Equal("https://demo", persisted.DemoLink);
			Assert.Equal(2, dbContext.CSGOMatchMaps.Count());
			Assert.Equal(16, dbContext.CSGOMatchMaps.Find(mapId)!.Team2Score);
			Assert.Contains(dbContext.CSGOMatchMaps, m => m.Map == CSGOMap.Nuke);
		}

		[Fact]
		public async Task DeleteCSGOMatch_Found_RemovesMatch()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var matchId = Guid.NewGuid();
			var otherId = Guid.NewGuid();
			dbContext.TournamentCSGOMatches.Add(new TournamentCSGOMatch { Id = matchId, Team1Id = Guid.NewGuid(), Team2Id = Guid.NewGuid() });
			dbContext.TournamentCSGOMatches.Add(new TournamentCSGOMatch { Id = otherId, Team1Id = Guid.NewGuid(), Team2Id = Guid.NewGuid() });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.DeleteCSGOMatch(matchId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			Assert.Equal(matchId, Assert.IsType<TournamentCSGOMatch>(okResult.Value).Id);
			Assert.Equal(otherId, Assert.Single(dbContext.TournamentCSGOMatches).Id);
		}

		[Fact]
		public async Task SubmitCSGOMatchMap_New_AddsMap()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var matchId = Guid.NewGuid();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitCSGOMatchMap(null, new CSGOMatchMap { CsgoMatchId = matchId, Map = CSGOMap.Overpass, Team1Score = 16 });

			var okResult = Assert.IsType<OkObjectResult>(result);
			Assert.Equal(CSGOMap.Overpass, Assert.IsType<CSGOMatchMap>(okResult.Value).Map);
			var persisted = Assert.Single(dbContext.CSGOMatchMaps);
			Assert.Equal(matchId, persisted.CsgoMatchId);
			Assert.Equal(16, persisted.Team1Score);
		}

		[Fact]
		public async Task SubmitCSGOMatchMap_Existing_UpdatesMap()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var matchId = Guid.NewGuid();
			var mapId = Guid.NewGuid();
			var teamId = Guid.NewGuid();
			dbContext.CSGOMatchMaps.Add(new CSGOMatchMap { Id = mapId, CsgoMatchId = matchId, Map = CSGOMap.Dust2 });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitCSGOMatchMap(mapId, new CSGOMatchMap
			{
				Id = mapId, CsgoMatchId = matchId, Map = CSGOMap.Train, TeamPickId = teamId, Team1Score = 16, Team2Score = 14
			});

			Assert.IsType<OkObjectResult>(result);
			var persisted = Assert.Single(dbContext.CSGOMatchMaps);
			Assert.Equal(CSGOMap.Train, persisted.Map);
			Assert.Equal(teamId, persisted.TeamPickId);
			Assert.Equal(14, persisted.Team2Score);
		}

		[Fact]
		public async Task DeleteCSGOMatchMap_Found_RemovesMap()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var mapId = Guid.NewGuid();
			dbContext.CSGOMatchMaps.Add(new CSGOMatchMap { Id = mapId, CsgoMatchId = Guid.NewGuid(), Map = CSGOMap.Dust2 });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.DeleteCSGOMatchMap(mapId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			Assert.Equal(mapId, Assert.IsType<CSGOMatchMap>(okResult.Value).Id);
			Assert.Empty(dbContext.CSGOMatchMaps);
		}

		#endregion

		#region StarCraft II matches

		[Fact]
		public async Task SubmitSC2Match_New_SavesMatchWithMapsAndLoadsPlayers()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			dbContext.Users.Add(new ApplicationUser { Id = "p1", UserName = "PlayerOne" });
			dbContext.Users.Add(new ApplicationUser { Id = "p2", UserName = "PlayerTwo" });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var match = new TournamentSC2Match
			{
				Player1Id = "p1", Player2Id = "p2", Player1Points = 1, Player2Points = 2,
				Maps = new List<SC2MatchMap>
				{
					new SC2MatchMap { Map = SC2Map.EverDreamLE, WinnerId = "p2" }
				}
			};
			var result = await controller.SubmitSC2Match(null, match);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var returned = Assert.IsType<TournamentSC2Match>(okResult.Value);
			Assert.Equal("PlayerOne", returned.Player1!.UserName);
			Assert.Equal("PlayerTwo", returned.Player2!.UserName);
			Assert.Equal("p2", returned.WinnerPlayerId);
			var persisted = Assert.Single(dbContext.TournamentSC2Matches);
			var map = Assert.Single(dbContext.SC2MatchMaps);
			Assert.Equal(persisted.Id, map.Sc2MatchId);
			Assert.Equal("p2", map.WinnerId);
		}

		[Fact]
		public async Task SubmitSC2Match_Existing_UpdatesMatchAndMaps()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var matchId = Guid.NewGuid();
			var mapId = Guid.NewGuid();
			dbContext.TournamentSC2Matches.Add(new TournamentSC2Match { Id = matchId, Player1Id = "p1", Player2Id = "p2" });
			dbContext.SC2MatchMaps.Add(new SC2MatchMap { Id = mapId, Sc2MatchId = matchId, Map = SC2Map.EverDreamLE });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var update = new TournamentSC2Match
			{
				Id = matchId, Player1Id = "p1", Player2Id = "p2", Player1Points = 2, Player2Points = 0,
				Player1Race = SC2Race.Zerg, VideoLink = "https://vod",
				Maps = new List<SC2MatchMap>
				{
					new SC2MatchMap { Id = mapId, Sc2MatchId = matchId, Map = SC2Map.EverDreamLE, WinnerId = "p1" },
					new SC2MatchMap { Sc2MatchId = matchId, Map = SC2Map.GoldenWallLE, WinnerId = "p1" }
				}
			};
			var result = await controller.SubmitSC2Match(matchId, update);

			var okResult = Assert.IsType<OkObjectResult>(result);
			Assert.Equal(matchId, Assert.IsType<TournamentSC2Match>(okResult.Value).Id);
			var persisted = Assert.Single(dbContext.TournamentSC2Matches);
			Assert.Equal(2, persisted.Player1Points);
			Assert.Equal(SC2Race.Zerg, persisted.Player1Race);
			Assert.Equal("https://vod", persisted.VideoLink);
			Assert.Equal(2, dbContext.SC2MatchMaps.Count());
			Assert.Equal("p1", dbContext.SC2MatchMaps.Find(mapId)!.WinnerId);
		}

		[Fact]
		public async Task DeleteSC2Match_Found_RemovesMatch()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var matchId = Guid.NewGuid();
			dbContext.TournamentSC2Matches.Add(new TournamentSC2Match { Id = matchId, Player1Id = "p1", Player2Id = "p2" });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.DeleteSC2Match(matchId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			Assert.Equal(matchId, Assert.IsType<TournamentSC2Match>(okResult.Value).Id);
			Assert.Empty(dbContext.TournamentSC2Matches);
		}

		[Fact]
		public async Task SubmitSC2MatchMap_New_AddsMap()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var matchId = Guid.NewGuid();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitSC2MatchMap(null, new SC2MatchMap { Sc2MatchId = matchId, Map = SC2Map.EverDreamLE, PlayerPickId = "p1" });

			var okResult = Assert.IsType<OkObjectResult>(result);
			Assert.Equal(SC2Map.EverDreamLE, Assert.IsType<SC2MatchMap>(okResult.Value).Map);
			var persisted = Assert.Single(dbContext.SC2MatchMaps);
			Assert.Equal(matchId, persisted.Sc2MatchId);
			Assert.Equal("p1", persisted.PlayerPickId);
		}

		[Fact]
		public async Task SubmitSC2MatchMap_Existing_UpdatesMap()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var matchId = Guid.NewGuid();
			var mapId = Guid.NewGuid();
			dbContext.SC2MatchMaps.Add(new SC2MatchMap { Id = mapId, Sc2MatchId = matchId, Map = SC2Map.EverDreamLE });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitSC2MatchMap(mapId, new SC2MatchMap
			{
				Id = mapId, Sc2MatchId = matchId, Map = SC2Map.GoldenWallLE, WinnerId = "p2", PlayerBanId = "p1"
			});

			Assert.IsType<OkObjectResult>(result);
			var persisted = Assert.Single(dbContext.SC2MatchMaps);
			Assert.Equal(SC2Map.GoldenWallLE, persisted.Map);
			Assert.Equal("p2", persisted.WinnerId);
			Assert.Equal("p1", persisted.PlayerBanId);
		}

		[Fact]
		public async Task DeleteSC2MatchMap_Found_RemovesMap()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var mapId = Guid.NewGuid();
			dbContext.SC2MatchMaps.Add(new SC2MatchMap { Id = mapId, Sc2MatchId = Guid.NewGuid(), Map = SC2Map.EverDreamLE });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.DeleteSC2MatchMap(mapId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			Assert.Equal(mapId, Assert.IsType<SC2MatchMap>(okResult.Value).Id);
			Assert.Empty(dbContext.SC2MatchMaps);
		}

		#endregion

		#region Registration hardening

		#region Languages

		[Fact]
		public async Task Register_SavesTheRequestLanguage_AndWritesTheEmailInIt()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "EBL", Active = true });
			dbContext.SaveChanges();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			using (new TestUtils.UICultureScope("de-DE"))
			{
				await controller.Register(new TournamentApplication
				{
					TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "player#1", CompanyId = "<Acme>", Email = NoSendEmail
				});
			}

			Assert.Equal("de", Assert.Single(dbContext.TournamentApplications).Language);
			_mockEmailService.Verify(s => s.SendEmailAsync(NoSendEmail, "Deine Anmeldung ist eingegangen",
				It.Is<string>(body => body.Contains("StarCraft-II-Liga, mit dem Battle-Tag player#1") && body.Contains("<b>&lt;Acme&gt;</b>"))), Times.Once);
		}

		[Fact]
		public async Task RegisterForBGE_SavesTheRequestLanguage_AndWritesTheEmailInIt()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "BGE Weekly", Active = true });
			dbContext.SaveChanges();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			using (new TestUtils.UICultureScope("bg"))
			{
				await controller.RegisterForBGE(null, new TournamentApplication
				{
					TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "player#1", Email = NoSendEmail, Language = "fr"
				});
			}

			Assert.Equal("bg", Assert.Single(dbContext.TournamentApplications).Language);
			_mockEmailService.Verify(s => s.SendEmailAsync(NoSendEmail, "BGE: Регистрацията е получена", It.Is<string>(body => body.Contains("BGE Weekly"))), Times.Once);
		}

		[Fact]
		public async Task RegisterForBGE_Update_KeepsTheLanguageOfTheRegistration()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			var appId = SeedRegistration(dbContext, tournamentId, "owner1");
			dbContext.TournamentApplications.Find(appId)!.Language = "sv";
			dbContext.SaveChanges();
			SetupAuthUser("owner1");
			var controller = CreateAuthenticatedController(dbContext, "owner1");

			await controller.RegisterForBGE(tournamentId, new TournamentApplication
			{
				Id = appId, TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "new#2", Email = "a@b.com", Language = "ro"
			});

			Assert.Equal("sv", Assert.Single(dbContext.TournamentApplications).Language);
		}

		[Fact]
		public async Task SendCheckinEmails_WritesEachEmailInTheLanguageOfItsRegistration()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "BGE Weekly" });
			dbContext.TournamentApplications.AddRange(
				new TournamentApplication { TournamentId = tournamentId, Email = "bg@example.com", FirstName = "Иван", Hash = "hash0001", Language = "bg" },
				new TournamentApplication { TournamentId = tournamentId, Email = "legacy@example.com", FirstName = "Old", Hash = "hash0002" });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");
			var mockUrl = new Mock<IUrlHelper>();
			mockUrl.SetupGet(u => u.ActionContext).Returns(controller.ControllerContext);
			mockUrl.Setup(u => u.Action(It.IsAny<UrlActionContext>())).Returns("https://test/api/tournament/checkin?id=1&hash=x");
			controller.Url = mockUrl.Object;

			await controller.SendCheckinEmails(tournamentId);

			_mockEmailService.Verify(s => s.SendEmailAsync("bg@example.com", "BGE: Време е за чекин",
				It.Is<string>(body => body.Contains("Здравей, Иван") && body.Contains("href='https://test/api/tournament/checkin?id=1&amp;hash=x'"))), Times.Once);
			_mockEmailService.Verify(s => s.SendEmailAsync("legacy@example.com", "BGE: Time to check in", It.IsAny<string>()), Times.Once);
		}

		[Fact]
		public async Task WeeklyCheckin_RedirectsToTheSiteInTheLanguageOfTheRegistration()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var appId = SeedRegistration(dbContext, Guid.NewGuid(), "u1");
			dbContext.TournamentApplications.Find(appId)!.Language = "nl";
			dbContext.SaveChanges();
			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.WeeklyCheckin(appId, "abc12345");

			Assert.Equal(CORSConfig.returnOrigin + "/nl/?message=tournament.checkedIn", Assert.IsType<RedirectResult>(result).Url);
		}

		#endregion

		private static Guid SeedRegistration(BellumGensDbContext dbContext, Guid tournamentId, string ownerId)
		{
			var appId = Guid.NewGuid();
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				Id = appId, TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "old#1",
				Email = "a@b.com", UserId = ownerId, Hash = "abc12345", State = TournamentApplicationState.Pending
			});
			dbContext.SaveChanges();
			return appId;
		}

		[Fact]
		public async Task RegisterForBGE_Update_ReturnsBadRequest_WhenUserIsNotOwnerOrAdmin()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			var appId = SeedRegistration(dbContext, tournamentId, "owner1");
			SetupAuthUser("user2");
			var controller = CreateAuthenticatedController(dbContext, "user2");

			var result = await controller.RegisterForBGE(tournamentId, new TournamentApplication
			{
				Id = appId, TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "hijack#1",
				Email = "evil@b.com", UserId = "user2", State = TournamentApplicationState.Confirmed
			});

			Assert.IsType<BadRequestObjectResult>(result);
			var persisted = Assert.Single(dbContext.TournamentApplications);
			Assert.Equal("owner1", persisted.UserId);
			Assert.Equal("old#1", persisted.BattleNetId);
			Assert.Equal(TournamentApplicationState.Pending, persisted.State);
		}

		[Fact]
		public async Task RegisterForBGE_Update_ByOwner_KeepsServerControlledFields()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			var appId = SeedRegistration(dbContext, tournamentId, "owner1");
			var submitted = dbContext.TournamentApplications.Find(appId)!.DateSubmitted;
			SetupAuthUser("owner1");
			var controller = CreateAuthenticatedController(dbContext, "owner1");

			var result = await controller.RegisterForBGE(tournamentId, new TournamentApplication
			{
				Id = appId, TournamentId = Guid.NewGuid(), Game = Game.StarCraft2, BattleNetId = "new#2",
				Email = "a@b.com", UserId = "someoneelse", Hash = "zzzzzzzz",
				State = TournamentApplicationState.Confirmed, DateSubmitted = submitted.AddDays(-30)
			});

			Assert.IsType<OkObjectResult>(result);
			var persisted = Assert.Single(dbContext.TournamentApplications);
			Assert.Equal("new#2", persisted.BattleNetId);
			Assert.Equal("owner1", persisted.UserId);
			Assert.Equal("abc12345", persisted.Hash);
			Assert.Equal(tournamentId, persisted.TournamentId);
			Assert.Equal(submitted, persisted.DateSubmitted);
			Assert.Equal(TournamentApplicationState.Pending, persisted.State);
		}

		[Theory]
		[InlineData("admin")]
		[InlineData("event-admin")]
		public async Task RegisterForBGE_Update_ByTournamentAdmin_CanChangeStateButNotOwner(string role)
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			var appId = SeedRegistration(dbContext, tournamentId, "owner1");
			SetupAuthUser("admin1", role);
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.RegisterForBGE(tournamentId, new TournamentApplication
			{
				Id = appId, TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "old#1",
				Email = "a@b.com", UserId = "admin1", State = TournamentApplicationState.Confirmed
			});

			Assert.IsType<OkObjectResult>(result);
			var persisted = Assert.Single(dbContext.TournamentApplications);
			Assert.Equal(TournamentApplicationState.Confirmed, persisted.State);
			Assert.Equal("owner1", persisted.UserId);
		}

		[Fact]
		public async Task RegisterForBGE_NewRegistration_IgnoresClientSuppliedState()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "BGE Weekly", Active = true });
			dbContext.SaveChanges();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.RegisterForBGE(null, new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "player#1",
				Email = NoSendEmail, State = TournamentApplicationState.Confirmed
			});

			Assert.IsType<OkObjectResult>(result);
			Assert.Equal(TournamentApplicationState.Pending, Assert.Single(dbContext.TournamentApplications).State);
		}

		[Fact]
		public async Task Register_WithoutCompany_IgnoresClientSuppliedState_AndCreatesNoCompany()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "EBL", Active = true });
			dbContext.SaveChanges();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.Register(new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "player#1",
				CompanyId = null, Email = NoSendEmail, State = TournamentApplicationState.Confirmed
			});

			Assert.IsType<OkObjectResult>(result);
			Assert.Equal(TournamentApplicationState.Pending, Assert.Single(dbContext.TournamentApplications).State);
			Assert.Empty(dbContext.Companies);
		}

		[Fact]
		public async Task Register_CSGO_NullTeamId_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.Register(new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.CSGO, TeamId = null, CompanyId = "Acme", Email = NoSendEmail
			});

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentApplications);
		}

		[Fact]
		public async Task WeeklyCheckin_UnknownApplication_ReturnsNotFound()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.WeeklyCheckin(Guid.NewGuid());

			Assert.IsType<NotFoundResult>(result);
		}

		[Theory]
		[InlineData(nameof(TournamentController.DeleteCSGOMatch))]
		[InlineData(nameof(TournamentController.DeleteCSGOMatchMap))]
		[InlineData(nameof(TournamentController.DeleteSC2Match))]
		[InlineData(nameof(TournamentController.DeleteSC2MatchMap))]
		public async Task DeleteMatchOrMap_UnknownId_ReturnsNotFound(string action)
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var controller = CreateAuthenticatedController(dbContext, "admin1");
			var id = Guid.NewGuid();

			var result = action switch
			{
				nameof(TournamentController.DeleteCSGOMatch) => await controller.DeleteCSGOMatch(id),
				nameof(TournamentController.DeleteCSGOMatchMap) => await controller.DeleteCSGOMatchMap(id),
				nameof(TournamentController.DeleteSC2Match) => await controller.DeleteSC2Match(id),
				_ => await controller.DeleteSC2MatchMap(id)
			};

			Assert.IsType<NotFoundResult>(result);
		}

		[Fact]
		public async Task SubmitCSGOGroup_New_ReturnsBadRequest_WhenNoActiveTournament()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			dbContext.Tournaments.Add(new Tournament { ID = Guid.NewGuid(), Name = "Old", Active = false });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitCSGOGroup(null, new TournamentCSGOGroup { Name = "Group A" });

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentCSGOGroups);
		}

		[Fact]
		public async Task SubmitSC2Group_New_ReturnsBadRequest_WhenNoActiveTournament()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitSC2Group(null, new TournamentSC2Group { Name = "Group A" });

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentSC2Groups);
		}

		#endregion

		#region Check-in notifications and null-safety

		private static IUrlHelper MockCheckinUrl(TournamentController controller)
		{
			var mockUrl = new Mock<IUrlHelper>();
			mockUrl.SetupGet(u => u.ActionContext).Returns(controller.ControllerContext);
			mockUrl.Setup(u => u.Action(It.IsAny<UrlActionContext>())).Returns("https://test/api/tournament/checkin");
			return mockUrl.Object;
		}

		[Fact]
		public async Task SendCheckinEmails_SendsPushNotificationWithOwnSubscriptions_ToEveryNonBannedRegistration()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "BGE Weekly" });
			dbContext.TournamentApplications.AddRange(
				new TournamentApplication { TournamentId = tournamentId, UserId = "u1", Email = NoSendEmail, Hash = "hash0001", State = TournamentApplicationState.Pending },
				new TournamentApplication { TournamentId = tournamentId, UserId = "u2", Email = NoSendEmail, Hash = "hash0002", State = TournamentApplicationState.Confirmed },
				new TournamentApplication { TournamentId = tournamentId, UserId = "u3", Email = NoSendEmail, Hash = "hash0003", State = TournamentApplicationState.Pending },
				new TournamentApplication { TournamentId = tournamentId, UserId = "nosubs", Email = NoSendEmail, Hash = "hash0004", State = TournamentApplicationState.Pending },
				new TournamentApplication { TournamentId = tournamentId, UserId = "banned", Email = NoSendEmail, Hash = "hash0005", State = TournamentApplicationState.Banned },
				new TournamentApplication { TournamentId = Guid.NewGuid(), UserId = "other", Email = NoSendEmail, Hash = "hash0006" });
			dbContext.BellumGensPushSubscriptions.AddRange(
				new BellumGensPushSubscription { UserId = "u1", Endpoint = "e-u1-a", P256dh = "p-u1-a", Auth = "a-u1-a" },
				new BellumGensPushSubscription { UserId = "u1", Endpoint = "e-u1-b", P256dh = "p-u1-b", Auth = "a-u1-b" },
				new BellumGensPushSubscription { UserId = "u2", Endpoint = "e-u2", P256dh = "p-u2", Auth = "a-u2" },
				new BellumGensPushSubscription { UserId = "u3", Endpoint = "e-u3", P256dh = "p-u3", Auth = "a-u3" },
				new BellumGensPushSubscription { UserId = "banned", Endpoint = "e-banned", P256dh = "p-banned", Auth = "a-banned" },
				new BellumGensPushSubscription { UserId = "other", Endpoint = "e-other", P256dh = "p-other", Auth = "a-other" });
			dbContext.SaveChanges();
			var pushed = new ConcurrentDictionary<string, (List<string> endpoints, string url)>();
			var duplicates = 0;
			_mockNotificationService
				.Setup(n => n.SendNotificationAsync(It.IsAny<List<BellumGensPushSubscription>>(), It.IsAny<TournamentApplication>(), It.IsAny<string>()))
				.Callback((List<BellumGensPushSubscription> subs, TournamentApplication app, string url) =>
				{
					if (!pushed.TryAdd(app.UserId, (subs.Select(s => s.Endpoint).OrderBy(e => e).ToList(), url)))
					{
						System.Threading.Interlocked.Increment(ref duplicates);
					}
				})
				.Returns(Task.CompletedTask);
			var controller = CreateAuthenticatedController(dbContext, "admin1");
			controller.Url = MockCheckinUrl(controller);

			var result = await controller.SendCheckinEmails(tournamentId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var message = Assert.IsType<ApiMessage>(okResult.Value);
			Assert.Equal("tournament.checkinEmailsSent", message.Code);
			Assert.Equal(4, message.Params!["count"]);
			// Emails to NoSendEmail fail, but that must not stop the push notifications.
			Assert.Equal(0, duplicates);
			Assert.Equal(new[] { "u1", "u2", "u3" }, pushed.Keys.OrderBy(k => k).ToArray());
			Assert.Equal(new[] { "e-u1-a", "e-u1-b" }, pushed["u1"].endpoints);
			Assert.Equal(new[] { "e-u2" }, pushed["u2"].endpoints);
			Assert.Equal(new[] { "e-u3" }, pushed["u3"].endpoints);
			Assert.All(pushed.Values, p => Assert.Equal("https://test/api/tournament/checkin", p.url));
		}

		[Fact]
		public async Task SendCheckinEmails_PushFailureForOneRegistration_StillNotifiesTheOthers()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "BGE Weekly" });
			dbContext.TournamentApplications.AddRange(
				new TournamentApplication { TournamentId = tournamentId, UserId = "u1", Email = NoSendEmail, Hash = "hash0001" },
				new TournamentApplication { TournamentId = tournamentId, UserId = "u2", Email = NoSendEmail, Hash = "hash0002" });
			dbContext.BellumGensPushSubscriptions.AddRange(
				new BellumGensPushSubscription { UserId = "u1", Endpoint = "e1", P256dh = "p1", Auth = "a1" },
				new BellumGensPushSubscription { UserId = "u2", Endpoint = "e2", P256dh = "p2", Auth = "a2" });
			dbContext.SaveChanges();
			var notified = new ConcurrentBag<string>();
			_mockNotificationService
				.Setup(n => n.SendNotificationAsync(It.IsAny<List<BellumGensPushSubscription>>(), It.IsAny<TournamentApplication>(), It.IsAny<string>()))
				.Returns((List<BellumGensPushSubscription> _, TournamentApplication app, string _) =>
				{
					if (app.UserId == "u1")
					{
						throw new InvalidOperationException("push failed");
					}
					notified.Add(app.UserId);
					return Task.CompletedTask;
				});
			var controller = CreateAuthenticatedController(dbContext, "admin1");
			controller.Url = MockCheckinUrl(controller);

			var result = await controller.SendCheckinEmails(tournamentId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			Assert.Equal(2, Assert.IsType<ApiMessage>(okResult.Value).Params!["count"]);
			Assert.Equal("u2", Assert.Single(notified));
		}

		[Fact]
		public void TournamentSC2Match_Maps_DefaultsToEmptyCollection()
		{
			var match = new TournamentSC2Match();

			Assert.NotNull(match.Maps);
			Assert.Empty(match.Maps);
		}

		[Fact]
		public async Task SubmitSC2Match_WithoutMaps_SavesMatch()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitSC2Match(null, new TournamentSC2Match { Player1Id = "p1", Player2Id = "p2", Player1Points = 1 });

			Assert.IsType<OkObjectResult>(result);
			Assert.Single(dbContext.TournamentSC2Matches);
			Assert.Empty(dbContext.SC2MatchMaps);
		}

		[Fact]
		public async Task SubmitSC2Match_NullMaps_SavesMatch()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitSC2Match(null, new TournamentSC2Match { Player1Id = "p1", Player2Id = "p2", Maps = null! });

			Assert.IsType<OkObjectResult>(result);
			Assert.Single(dbContext.TournamentSC2Matches);
		}

		[Fact]
		public async Task SubmitCSGOMatch_NullMaps_SavesMatch()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitCSGOMatch(null, new TournamentCSGOMatch { Team1Id = Guid.NewGuid(), Team2Id = Guid.NewGuid(), Maps = null! });

			Assert.IsType<OkObjectResult>(result);
			Assert.Single(dbContext.TournamentCSGOMatches);
		}

		[Fact]
		public async Task DeleteRegistraion_Admin_UnknownId_ReturnsNotFound()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SetupAuthUser("admin1", "admin");
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.DeleteRegistraion(Guid.NewGuid());

			Assert.IsType<NotFoundResult>(result);
		}

		[Fact]
		public async Task RegisterForBGE_NewRegistration_UnknownTournament_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.RegisterForBGE(null, new TournamentApplication
			{
				TournamentId = Guid.NewGuid(), Game = Game.StarCraft2, BattleNetId = "player#1",
				CompanyId = "Acme", Email = NoSendEmail
			});

			var badResult = Assert.IsType<BadRequestObjectResult>(result);
			Assert.Equal("tournament.notFound", TestUtils.ProblemCode(badResult.Value));
			Assert.Empty(dbContext.TournamentApplications);
			Assert.Empty(dbContext.Companies);
		}

		// An authenticated principal whose account no longer exists (FindByIdAsync returns null).
		[Theory]
		[InlineData(nameof(TournamentController.Register))]
		[InlineData(nameof(TournamentController.RegisterForBGE) + "Create")]
		[InlineData(nameof(TournamentController.RegisterForBGE) + "Update")]
		[InlineData(nameof(TournamentController.GetUserRegistrations))]
		[InlineData(nameof(TournamentController.WeeklyCheckin))]
		[InlineData(nameof(TournamentController.DeleteRegistraion))]
		public async Task UserEndpoints_UnknownAuthenticatedUser_ReturnUnauthorized(string action)
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			var appId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "BGE Weekly", Active = true });
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				Id = appId, TournamentId = tournamentId, UserId = "owner", Game = Game.StarCraft2,
				BattleNetId = "owner#1", Email = NoSendEmail, Hash = "hash0001", State = TournamentApplicationState.Pending
			});
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "ghost");
			var application = new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.CSGO, TeamId = Guid.NewGuid(), BattleNetId = "ghost#1",
				CompanyId = "Acme", Email = NoSendEmail
			};

			var result = action switch
			{
				nameof(TournamentController.Register) => await controller.Register(application),
				nameof(TournamentController.RegisterForBGE) + "Create" => await controller.RegisterForBGE(null, application),
				nameof(TournamentController.RegisterForBGE) + "Update" => await controller.RegisterForBGE(tournamentId, new TournamentApplication { Id = appId, TournamentId = tournamentId, Email = NoSendEmail }),
				nameof(TournamentController.GetUserRegistrations) => await controller.GetUserRegistrations(),
				nameof(TournamentController.WeeklyCheckin) => await controller.WeeklyCheckin(appId),
				_ => await controller.DeleteRegistraion(appId)
			};

			Assert.IsType<UnauthorizedResult>(result);
			var persisted = Assert.Single(dbContext.TournamentApplications);
			Assert.Equal(TournamentApplicationState.Pending, persisted.State);
			Assert.Equal("owner", persisted.UserId);
		}

		[Fact]
		public async Task GetRegistrationForTournament_UnknownAuthenticatedUser_ReturnsNull()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.TournamentApplications.Add(new TournamentApplication { TournamentId = tournamentId, UserId = "owner", Email = NoSendEmail });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "ghost");

			var result = await controller.GetRegistrationForTournament(tournamentId);

			Assert.Null(result);
		}

		[Fact]
		public async Task GetSC2Registrations_SkipsRegistrationsWithoutUser()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "SC2Tourney", Active = true });
			dbContext.Users.Add(new ApplicationUser { Id = "sc2player", UserName = "sc2user" });
			dbContext.TournamentApplications.AddRange(
				new TournamentApplication { TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "player#1", Email = "a@b.com", UserId = "sc2player" },
				new TournamentApplication { TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "orphan#1", Email = "c@d.com", UserId = null });
			dbContext.SaveChanges();
			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetSC2sRegistrations(tournamentId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var registrations = Assert.IsAssignableFrom<List<TournamentSC2Participant>>(okResult.Value);
			Assert.Equal("player#1", Assert.Single(registrations).BattleTag);
		}

		[Fact]
		public async Task GetCSGORegistrations_ComputesRoundDifferenceFromMatchMaps()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			var teamId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "CSGOTourney", Active = true });
			dbContext.CSGOTeams.Add(new CSGOTeam { TeamId = teamId, TeamName = "Team1", CustomUrl = "team-1", SteamGroupId = "sg1" });
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.CSGO, TeamId = teamId, Email = "a@b.com", UserId = "u1"
			});
			var match = new TournamentCSGOMatch { TournamentId = tournamentId, Team1Id = teamId, Team2Id = Guid.NewGuid(), Team1Points = 2, Team2Points = 1 };
			match.Maps.Add(new CSGOMatchMap { Map = CSGOMap.Dust2, Team1Score = 16, Team2Score = 10 });
			match.Maps.Add(new CSGOMatchMap { Map = CSGOMap.Inferno, Team1Score = 12, Team2Score = 16 });
			dbContext.TournamentCSGOMatches.Add(match);
			dbContext.SaveChanges();
			// Simulate a fresh request: nothing is tracked, so maps are only there if the query loads them.
			dbContext.ChangeTracker.Clear();
			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetCSGORegistrations(tournamentId);

			var okResult = Assert.IsType<OkObjectResult>(result);
			var participant = Assert.Single(Assert.IsAssignableFrom<List<TournamentCSGOParticipant>>(okResult.Value));
			Assert.Equal(2, participant.TeamPoints);
			Assert.Equal(1, participant.Wins);
			Assert.Equal(2, participant.RoundDifference);
		}

		#endregion

		#region Upsert key pinning

		[Fact]
		public async Task ConfirmRegistration_KeepsIdentityFields_WhileUpdatingState()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var appId = Guid.NewGuid();
			var tournamentId = Guid.NewGuid();
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				Id = appId, TournamentId = tournamentId, UserId = "u1", Hash = "abc12345",
				Game = Game.StarCraft2, BattleNetId = "p#1", Email = "a@b.com", State = TournamentApplicationState.Pending
			});
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.ConfirmRegistration(appId, new TournamentApplication
			{
				Game = Game.StarCraft2, BattleNetId = "p#1", Email = "a@b.com", State = TournamentApplicationState.Confirmed
			});

			Assert.IsType<OkObjectResult>(result);
			var persisted = Assert.Single(dbContext.TournamentApplications);
			Assert.Equal(TournamentApplicationState.Confirmed, persisted.State);
			Assert.Equal("u1", persisted.UserId);
			Assert.Equal("abc12345", persisted.Hash);
			Assert.Equal(tournamentId, persisted.TournamentId);
		}

		[Fact]
		public async Task SubmitCSGOGroup_Existing_UpdatesEntity_WhenBodyIdIsMissing()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var groupId = Guid.NewGuid();
			var tournamentId = Guid.NewGuid();
			dbContext.TournamentCSGOGroups.Add(new TournamentCSGOGroup { Id = groupId, Name = "Old", TournamentId = tournamentId });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitCSGOGroup(groupId, new TournamentCSGOGroup { Name = "Renamed", TournamentId = tournamentId });

			Assert.IsType<OkObjectResult>(result);
			var persisted = Assert.Single(dbContext.TournamentCSGOGroups);
			Assert.Equal(groupId, persisted.Id);
			Assert.Equal("Renamed", persisted.Name);
		}

		[Fact]
		public async Task SubmitSC2MatchMap_Existing_UpdatesEntity_WhenBodyIdDiffers()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var mapId = Guid.NewGuid();
			var matchId = Guid.NewGuid();
			dbContext.SC2MatchMaps.Add(new SC2MatchMap { Id = mapId, Sc2MatchId = matchId });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitSC2MatchMap(mapId, new SC2MatchMap { Id = Guid.NewGuid(), Sc2MatchId = matchId, WinnerId = "p1" });

			Assert.IsType<OkObjectResult>(result);
			var persisted = Assert.Single(dbContext.SC2MatchMaps);
			Assert.Equal(mapId, persisted.Id);
			Assert.Equal("p1", persisted.WinnerId);
		}

		#endregion

		#region Emails

		[Fact]
		public async Task SendCheckinEmails_EmailsEveryNonBannedRegistrationWithItsCheckinLink()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "BGE Weekly" });
			dbContext.TournamentApplications.AddRange(
				new TournamentApplication { TournamentId = tournamentId, UserId = "u1", Email = "u1@example.com", Hash = "hash0001", State = TournamentApplicationState.Pending },
				new TournamentApplication { TournamentId = tournamentId, UserId = "u2", Email = "u2@example.com", Hash = "hash0002", State = TournamentApplicationState.Confirmed },
				new TournamentApplication { TournamentId = tournamentId, UserId = "u3", Email = "u3@example.com", Hash = "hash0003", State = TournamentApplicationState.Banned },
				new TournamentApplication { TournamentId = Guid.NewGuid(), UserId = "u4", Email = "u4@example.com", Hash = "hash0004" });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");
			var mockUrl = new Mock<IUrlHelper>();
			mockUrl.SetupGet(u => u.ActionContext).Returns(controller.ControllerContext);
			mockUrl.Setup(u => u.Action(It.IsAny<UrlActionContext>())).Returns("https://test/api/tournament/checkin");
			controller.Url = mockUrl.Object;

			await controller.SendCheckinEmails(tournamentId);

			_mockEmailService.Verify(e => e.SendEmailAsync("u1@example.com", It.IsAny<string>(), It.Is<string>(b => b.Contains("https://test/api/tournament/checkin"))), Times.Once);
			_mockEmailService.Verify(e => e.SendEmailAsync("u2@example.com", It.IsAny<string>(), It.Is<string>(b => b.Contains("https://test/api/tournament/checkin"))), Times.Once);
			_mockEmailService.Verify(e => e.SendEmailAsync("u3@example.com", It.IsAny<string>(), It.IsAny<string>()), Times.Never);
			_mockEmailService.Verify(e => e.SendEmailAsync("u4@example.com", It.IsAny<string>(), It.IsAny<string>()), Times.Never);
		}

		[Fact]
		public async Task Register_SC2_Success_EmailsRegistrationConfirmation()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "EBL", Active = true });
			dbContext.SaveChanges();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.Register(new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "player#1", Email = "player1@example.com"
			});

			Assert.IsType<OkObjectResult>(result);
			_mockEmailService.Verify(e => e.SendEmailAsync("player1@example.com", It.IsAny<string>(), It.Is<string>(b => b.Contains("player#1"))), Times.Once);
		}

		[Fact]
		public async Task RegisterForBGE_NewRegistration_EmailsRegistrationConfirmation()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "BGE Weekly", Active = true });
			dbContext.SaveChanges();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.RegisterForBGE(null, new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.StarCraft2, BattleNetId = "player#1", Email = "player1@example.com"
			});

			Assert.IsType<OkObjectResult>(result);
			_mockEmailService.Verify(e => e.SendEmailAsync("player1@example.com", It.IsAny<string>(), It.Is<string>(b => b.Contains("BGE Weekly"))), Times.Once);
		}

		#endregion

		#region User tournaments

		private static TournamentViewModel NewTournament(string name = "My Cup", TournamentVisibility visibility = TournamentVisibility.Public)
		{
			return new TournamentViewModel
			{
				Name = name,
				Visibility = visibility,
				Status = TournamentStatus.Draft,
				Game = Game.StarCraft2,
				StartDate = new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero),
				EndDate = new DateTimeOffset(2026, 7, 2, 0, 0, 0, TimeSpan.Zero),
				MaxParticipants = 8,
				PrizePool = "$100"
			};
		}

		private static Tournament SeedTournament(BellumGensDbContext dbContext, string creatorId, string? inviteCode = null,
			TournamentStatus status = TournamentStatus.Draft, TournamentVisibility visibility = TournamentVisibility.Private, int? maxParticipants = null)
		{
			var tournament = new Tournament
			{
				ID = Guid.NewGuid(), Name = "Seeded", CreatorId = creatorId, InviteCode = inviteCode,
				Status = status, Visibility = visibility, MaxParticipants = maxParticipants, Game = Game.StarCraft2
			};
			dbContext.Tournaments.Add(tournament);
			dbContext.SaveChanges();
			return tournament;
		}

		[Fact]
		public async Task CreateTournament_ByUser_CreatesOwnedDraftWithoutInviteCode()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");
			var model = NewTournament("  My Cup  ");
			model.Active = true;

			var result = await controller.CreateTournament(model);

			var saved = Assert.IsType<Tournament>(Assert.IsType<OkObjectResult>(result).Value);
			Assert.NotEqual(Guid.Empty, saved.ID);
			Assert.Equal("My Cup", saved.Name);
			Assert.Equal("user1", saved.CreatorId);
			Assert.False(saved.Active);
			Assert.Equal(TournamentStatus.Draft, saved.Status);
			Assert.Equal(TournamentVisibility.Public, saved.Visibility);
			Assert.Equal(Game.StarCraft2, saved.Game);
			Assert.Equal(8, saved.MaxParticipants);
			Assert.Equal("$100", saved.PrizePool);
			Assert.Null(saved.InviteCode);
			Assert.Single(dbContext.Tournaments);
		}

		[Theory]
		[InlineData(TournamentVisibility.Private)]
		[InlineData(TournamentVisibility.InviteOnly)]
		public async Task CreateTournament_NonPublic_GeneratesInviteCode(TournamentVisibility visibility)
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.CreateTournament(NewTournament(visibility: visibility));

			var saved = Assert.IsType<Tournament>(Assert.IsType<OkObjectResult>(result).Value);
			Assert.NotNull(saved.InviteCode);
			Assert.Equal(Tournament.InviteCodeLength, saved.InviteCode!.Length);
			Assert.Equal(saved.InviteCode, saved.InviteCode.ToUpperInvariant());
		}

		[Fact]
		public async Task CreateTournament_WithoutAccount_ReturnsUnauthorized()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var controller = CreateAuthenticatedController(dbContext, "ghost");

			var result = await controller.CreateTournament(NewTournament());

			Assert.IsType<UnauthorizedResult>(result);
			Assert.Empty(dbContext.Tournaments);
		}

		[Theory]
		[InlineData("   ", 8, 1, "name")]
		[InlineData("Cup", 1, 1, "at least 2")]
		[InlineData("Cup", 8, -1, "end before")]
		public async Task CreateTournament_InvalidValues_ReturnsBadRequest(string name, int maxParticipants, int durationDays, string message)
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");
			var model = NewTournament(name);
			model.MaxParticipants = maxParticipants;
			model.EndDate = model.StartDate!.Value.AddDays(durationDays);

			var result = await controller.CreateTournament(model);

			var badRequest = Assert.IsType<BadRequestObjectResult>(result);
			Assert.Contains(message, Assert.IsType<ApiProblemDetails>(badRequest.Value).Detail, StringComparison.OrdinalIgnoreCase);
			Assert.Empty(dbContext.Tournaments);
		}

		[Fact]
		public async Task CreateTournament_UpdateByOwner_KeepsServerManagedFields()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var existing = SeedTournament(dbContext, "owner", "CODE1234", TournamentStatus.Open);
			existing.Logo = "logo.png";
			dbContext.SaveChanges();
			SetupAuthUser("owner");
			var controller = CreateAuthenticatedController(dbContext, "owner");
			// The tournament form sends no logo, no active flag and always a draft status
			var model = NewTournament("Renamed", TournamentVisibility.InviteOnly);
			model.ID = existing.ID;

			var result = await controller.CreateTournament(model);

			var saved = Assert.IsType<Tournament>(Assert.IsType<OkObjectResult>(result).Value);
			Assert.Equal("Renamed", saved.Name);
			Assert.Equal("owner", saved.CreatorId);
			Assert.Equal("CODE1234", saved.InviteCode);
			Assert.Equal("logo.png", saved.Logo);
			Assert.Equal(TournamentStatus.Open, saved.Status);
			Assert.Equal(TournamentVisibility.InviteOnly, saved.Visibility);
		}

		[Fact]
		public async Task CreateTournament_UpdateMovesStatusForward()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var existing = SeedTournament(dbContext, "owner", "CODE1234");
			SetupAuthUser("owner");
			var controller = CreateAuthenticatedController(dbContext, "owner");
			var model = NewTournament();
			model.ID = existing.ID;
			model.Status = TournamentStatus.Open;

			var result = await controller.CreateTournament(model);

			Assert.IsType<OkObjectResult>(result);
			Assert.Equal(TournamentStatus.Open, dbContext.Tournaments.Find(existing.ID)!.Status);
		}

		[Fact]
		public async Task CreateTournament_UpdateByNonOwner_ReturnsForbidden()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var existing = SeedTournament(dbContext, "owner");
			SetupAuthUser("intruder");
			var controller = CreateAuthenticatedController(dbContext, "intruder");
			var model = NewTournament("Hijacked");
			model.ID = existing.ID;

			var result = await controller.CreateTournament(model);

			var forbidden = Assert.IsType<ObjectResult>(result);
			Assert.Equal(403, forbidden.StatusCode);
			Assert.Equal("Seeded", dbContext.Tournaments.Find(existing.ID)!.Name);
		}

		[Fact]
		public async Task CreateTournament_UpdateByAdmin_UpdatesAnyTournament()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var existing = SeedTournament(dbContext, "owner");
			SetupAuthUser("admin1", "admin");
			var controller = CreateAuthenticatedController(dbContext, "admin1");
			var model = NewTournament("Moderated");
			model.ID = existing.ID;

			var result = await controller.CreateTournament(model);

			Assert.IsType<OkObjectResult>(result);
			var stored = dbContext.Tournaments.Find(existing.ID)!;
			Assert.Equal("Moderated", stored.Name);
			Assert.Equal("owner", stored.CreatorId);
		}

		[Fact]
		public async Task CreateTournament_UpdateUnknownId_ReturnsNotFound()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");
			var model = NewTournament();
			model.ID = Guid.NewGuid();

			var result = await controller.CreateTournament(model);

			Assert.IsType<NotFoundObjectResult>(result);
			Assert.Empty(dbContext.Tournaments);
		}

		[Fact]
		public async Task CreateTournament_UpdateBelowParticipantCount_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var existing = SeedTournament(dbContext, "owner");
			for (int i = 0; i < 3; i++)
			{
				dbContext.TournamentApplications.Add(new TournamentApplication { TournamentId = existing.ID, UserId = "p" + i, Email = NoSendEmail });
			}
			dbContext.SaveChanges();
			SetupAuthUser("owner");
			var controller = CreateAuthenticatedController(dbContext, "owner");
			var model = NewTournament();
			model.ID = existing.ID;
			model.MaxParticipants = 2;

			var result = await controller.CreateTournament(model);

			var badRequest = Assert.IsType<BadRequestObjectResult>(result);
			var problem = Assert.IsType<ApiProblemDetails>(badRequest.Value);
			Assert.Equal("tournament.overParticipantLimit", problem.Code);
			Assert.Equal(3, problem.Params!["participants"]);
		}

		[Fact]
		public async Task CreateTournament_AdminTogglesActive_StatusFollows()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var existing = SeedTournament(dbContext, null!, status: TournamentStatus.Open, visibility: TournamentVisibility.Public);
			SetupAuthUser("admin1", "admin");
			var controller = CreateAuthenticatedController(dbContext, "admin1");
			var model = NewTournament();
			model.ID = existing.ID;
			model.Status = TournamentStatus.Open;
			model.Active = true;

			await controller.CreateTournament(model);
			Assert.Equal(TournamentStatus.InProgress, dbContext.Tournaments.Find(existing.ID)!.Status);

			model.Status = TournamentStatus.InProgress;
			model.Active = false;
			await controller.CreateTournament(model);
			var stored = dbContext.Tournaments.Find(existing.ID)!;
			Assert.False(stored.Active);
			Assert.Equal(TournamentStatus.Completed, stored.Status);
		}

		[Fact]
		public async Task JoinTournament_ValidCode_AddsConfirmedParticipantAndHidesCode()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournament = SeedTournament(dbContext, "owner", "ABCD2345", maxParticipants: 4);
			var user = SetupAuthUser("player1");
			user.Email = NoSendEmail;
			user.BattleNetId = "player#1";
			var controller = CreateAuthenticatedController(dbContext, "player1");

			var result = await controller.JoinTournament(new TournamentJoinViewModel { InviteCode = "  abcd2345 " });

			var joined = Assert.IsType<Tournament>(Assert.IsType<OkObjectResult>(result).Value);
			Assert.Equal(tournament.ID, joined.ID);
			Assert.Null(joined.InviteCode);
			Assert.Equal("ABCD2345", dbContext.Tournaments.AsNoTracking().Single(t => t.ID == tournament.ID).InviteCode);
			var application = Assert.Single(dbContext.TournamentApplications);
			Assert.Equal("player1", application.UserId);
			Assert.Equal(tournament.ID, application.TournamentId);
			Assert.Equal(Game.StarCraft2, application.Game);
			Assert.Equal("player#1", application.BattleNetId);
			Assert.Equal(TournamentApplicationState.Confirmed, application.State);
			Assert.False(string.IsNullOrEmpty(application.Hash));
		}

		private Tournament SeedDota2JoinTournament(BellumGensDbContext dbContext, Guid teamId, bool isAdmin = true, Game teamGame = Game.Dota2)
		{
			var tournament = SeedTournament(dbContext, "owner", "DOTA2345");
			tournament.Game = Game.Dota2;
			dbContext.CSGOTeams.Add(new CSGOTeam { TeamId = teamId, TeamName = "Dota Team", CustomUrl = "dota-team", Game = teamGame });
			dbContext.TeamMembers.Add(new TeamMember { TeamId = teamId, UserId = "player1", IsActive = true, IsAdmin = isAdmin });
			dbContext.SaveChanges();
			var user = SetupAuthUser("player1");
			user.Email = NoSendEmail;
			return tournament;
		}

		[Fact]
		public async Task JoinTournament_Dota2_WithATeamTheUserManages_RegistersTheTeam()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var teamId = Guid.NewGuid();
			var tournament = SeedDota2JoinTournament(dbContext, teamId);
			var controller = CreateAuthenticatedController(dbContext, "player1");

			var result = await controller.JoinTournament(new TournamentJoinViewModel { InviteCode = "DOTA2345", TeamId = teamId });

			Assert.IsType<OkObjectResult>(result);
			var application = Assert.Single(dbContext.TournamentApplications);
			Assert.Equal((tournament.ID, Game.Dota2, (Guid?)teamId), (application.TournamentId, application.Game, application.TeamId));
		}

		[Fact]
		public async Task JoinTournament_Dota2_WithoutATeam_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SeedDota2JoinTournament(dbContext, Guid.NewGuid());
			var controller = CreateAuthenticatedController(dbContext, "player1");

			var result = await controller.JoinTournament(new TournamentJoinViewModel { InviteCode = "DOTA2345" });

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentApplications);
		}

		[Fact]
		public async Task JoinTournament_Dota2_WithATeamTheUserDoesNotManage_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var teamId = Guid.NewGuid();
			SeedDota2JoinTournament(dbContext, teamId, isAdmin: false);
			var controller = CreateAuthenticatedController(dbContext, "player1");

			var result = await controller.JoinTournament(new TournamentJoinViewModel { InviteCode = "DOTA2345", TeamId = teamId });

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentApplications);
		}

		[Fact]
		public async Task JoinTournament_Dota2_WithACounterStrikeTeam_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var teamId = Guid.NewGuid();
			SeedDota2JoinTournament(dbContext, teamId, teamGame: Game.CSGO);
			var controller = CreateAuthenticatedController(dbContext, "player1");

			var result = await controller.JoinTournament(new TournamentJoinViewModel { InviteCode = "DOTA2345", TeamId = teamId });

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentApplications);
		}

		[Fact]
		public async Task JoinTournament_UnknownCode_ReturnsNotFound()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SeedTournament(dbContext, "owner", "ABCD2345");
			SetupAuthUser("player1");
			var controller = CreateAuthenticatedController(dbContext, "player1");

			var result = await controller.JoinTournament(new TournamentJoinViewModel { InviteCode = "WRONG123" });

			Assert.IsType<NotFoundObjectResult>(result);
			Assert.Empty(dbContext.TournamentApplications);
		}

		[Fact]
		public async Task JoinTournament_BlankCode_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SetupAuthUser("player1");
			var controller = CreateAuthenticatedController(dbContext, "player1");

			var result = await controller.JoinTournament(new TournamentJoinViewModel { InviteCode = "   " });

			Assert.IsType<BadRequestObjectResult>(result);
		}

		[Fact]
		public async Task JoinTournament_WithoutAccount_ReturnsUnauthorized()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SeedTournament(dbContext, "owner", "ABCD2345");
			var controller = CreateAuthenticatedController(dbContext, "ghost");

			var result = await controller.JoinTournament(new TournamentJoinViewModel { InviteCode = "ABCD2345" });

			Assert.IsType<UnauthorizedResult>(result);
		}

		[Fact]
		public async Task JoinTournament_Full_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournament = SeedTournament(dbContext, "owner", "ABCD2345", maxParticipants: 2);
			dbContext.TournamentApplications.AddRange(
				new TournamentApplication { TournamentId = tournament.ID, UserId = "p1", Email = NoSendEmail },
				new TournamentApplication { TournamentId = tournament.ID, UserId = "p2", Email = NoSendEmail });
			dbContext.SaveChanges();
			SetupAuthUser("player3");
			var controller = CreateAuthenticatedController(dbContext, "player3");

			var result = await controller.JoinTournament(new TournamentJoinViewModel { InviteCode = "ABCD2345" });

			var badRequest = Assert.IsType<BadRequestObjectResult>(result);
			Assert.Equal("tournament.full", TestUtils.ProblemCode(badRequest.Value));
			Assert.Equal(2, dbContext.TournamentApplications.Count());
		}

		[Fact]
		public async Task JoinTournament_BannedParticipantsDontCountTowardsCapacity()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournament = SeedTournament(dbContext, "owner", "ABCD2345", maxParticipants: 2);
			dbContext.TournamentApplications.AddRange(
				new TournamentApplication { TournamentId = tournament.ID, UserId = "p1", Email = NoSendEmail },
				new TournamentApplication { TournamentId = tournament.ID, UserId = "p2", Email = NoSendEmail, State = TournamentApplicationState.Banned });
			dbContext.SaveChanges();
			SetupAuthUser("player3");
			var controller = CreateAuthenticatedController(dbContext, "player3");

			var result = await controller.JoinTournament(new TournamentJoinViewModel { InviteCode = "ABCD2345" });

			Assert.IsType<OkObjectResult>(result);
		}

		[Theory]
		[InlineData(TournamentStatus.InProgress)]
		[InlineData(TournamentStatus.Completed)]
		[InlineData(TournamentStatus.Cancelled)]
		public async Task JoinTournament_NotAcceptingParticipants_ReturnsBadRequest(TournamentStatus status)
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SeedTournament(dbContext, "owner", "ABCD2345", status);
			SetupAuthUser("player1");
			var controller = CreateAuthenticatedController(dbContext, "player1");

			var result = await controller.JoinTournament(new TournamentJoinViewModel { InviteCode = "ABCD2345" });

			var badRequest = Assert.IsType<BadRequestObjectResult>(result);
			Assert.Equal("tournament.closed", TestUtils.ProblemCode(badRequest.Value));
			Assert.Empty(dbContext.TournamentApplications);
		}

		[Fact]
		public async Task JoinTournament_Twice_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SeedTournament(dbContext, "owner", "ABCD2345", TournamentStatus.Open);
			SetupAuthUser("player1");
			var controller = CreateAuthenticatedController(dbContext, "player1");

			Assert.IsType<OkObjectResult>(await controller.JoinTournament(new TournamentJoinViewModel { InviteCode = "ABCD2345" }));
			var result = await controller.JoinTournament(new TournamentJoinViewModel { InviteCode = "ABCD2345" });

			var badRequest = Assert.IsType<BadRequestObjectResult>(result);
			Assert.Equal("tournament.alreadyJoined", TestUtils.ProblemCode(badRequest.Value));
			Assert.Single(dbContext.TournamentApplications);
		}

		[Fact]
		public async Task GetMyTournaments_ReturnsOnlyOwnedTournamentsWithInviteCodes()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var mine = SeedTournament(dbContext, "user1", "MINE2345");
			var joined = SeedTournament(dbContext, "other", "THEM2345");
			dbContext.TournamentApplications.Add(new TournamentApplication { TournamentId = joined.ID, UserId = "user1", Email = NoSendEmail });
			dbContext.SaveChanges();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.GetMyTournaments();

			var tournaments = Assert.IsAssignableFrom<List<Tournament>>(Assert.IsType<OkObjectResult>(result).Value);
			var tournament = Assert.Single(tournaments);
			Assert.Equal(mine.ID, tournament.ID);
			Assert.Equal("MINE2345", tournament.InviteCode);
		}

		[Fact]
		public async Task GetMyTournaments_WithoutAccount_ReturnsUnauthorized()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var controller = CreateAuthenticatedController(dbContext, "ghost");

			Assert.IsType<UnauthorizedResult>(await controller.GetMyTournaments());
		}

		[Fact]
		public async Task DeleteTournament_ByOwner_RemovesTournamentRegistrationsAndMatches()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournament = SeedTournament(dbContext, "owner");
			var other = SeedTournament(dbContext, "owner");
			dbContext.TournamentApplications.Add(new TournamentApplication { TournamentId = tournament.ID, UserId = "p1", Email = NoSendEmail });
			dbContext.TournamentSC2Matches.Add(new TournamentSC2Match { TournamentId = tournament.ID });
			dbContext.TournamentSC2Matches.Add(new TournamentSC2Match { TournamentId = other.ID });
			dbContext.SaveChanges();
			SetupAuthUser("owner");
			var controller = CreateAuthenticatedController(dbContext, "owner");

			var result = await controller.DeleteTournament(tournament.ID);

			Assert.Equal(tournament.ID, Assert.IsType<OkObjectResult>(result).Value);
			Assert.Equal(other.ID, Assert.Single(dbContext.Tournaments).ID);
			Assert.Empty(dbContext.TournamentApplications);
			Assert.Equal(other.ID, Assert.Single(dbContext.TournamentSC2Matches).TournamentId);
		}

		[Fact]
		public async Task DeleteTournament_WithGroupParticipants_RemovesThem()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournament = SeedTournament(dbContext, "owner");
			var other = SeedTournament(dbContext, "owner");
			var app = new TournamentApplication { TournamentId = tournament.ID, UserId = "p1", Email = NoSendEmail };
			var otherApp = new TournamentApplication { TournamentId = other.ID, UserId = "p1", Email = NoSendEmail };
			var group = new TournamentSC2Group { Id = Guid.NewGuid(), Name = "Group A", TournamentId = tournament.ID };
			var otherGroup = new TournamentSC2Group { Id = Guid.NewGuid(), Name = "Group A", TournamentId = other.ID };
			dbContext.TournamentApplications.AddRange(app, otherApp);
			dbContext.TournamentSC2Groups.AddRange(group, otherGroup);
			dbContext.SaveChanges();
			dbContext.TournamentGroupParticipants.Add(new TournamentGroupParticipant { TournamentGroupId = group.Id, TournamentApplicationId = app.Id });
			dbContext.TournamentGroupParticipants.Add(new TournamentGroupParticipant { TournamentGroupId = otherGroup.Id, TournamentApplicationId = otherApp.Id });
			dbContext.SaveChanges();
			dbContext.ChangeTracker.Clear();
			SetupAuthUser("owner");
			var controller = CreateAuthenticatedController(dbContext, "owner");

			var result = await controller.DeleteTournament(tournament.ID);

			Assert.IsType<OkObjectResult>(result);
			Assert.Equal(otherApp.Id, Assert.Single(dbContext.TournamentGroupParticipants).TournamentApplicationId);
		}

		[Fact]
		public async Task DeleteTournament_ByNonOwner_ReturnsForbidden()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournament = SeedTournament(dbContext, "owner");
			SetupAuthUser("intruder", "event-admin");
			var controller = CreateAuthenticatedController(dbContext, "intruder");

			var result = await controller.DeleteTournament(tournament.ID);

			Assert.Equal(403, Assert.IsType<ObjectResult>(result).StatusCode);
			Assert.Single(dbContext.Tournaments);
		}

		[Fact]
		public async Task DeleteTournament_ByAdmin_DeletesAnyTournament()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournament = SeedTournament(dbContext, "owner");
			SetupAuthUser("admin1", "admin");
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.DeleteTournament(tournament.ID);

			Assert.IsType<OkObjectResult>(result);
			Assert.Empty(dbContext.Tournaments);
		}

		[Fact]
		public async Task DeleteTournament_NotFound_ReturnsNotFound()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SetupAuthUser("admin1", "admin");
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			Assert.IsType<NotFoundObjectResult>(await controller.DeleteTournament(Guid.NewGuid()));
		}

		[Fact]
		public async Task GetTournaments_ExcludesPrivateTournamentsAndHidesInviteCodes()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SeedTournament(dbContext, "owner", "PRIV2345", visibility: TournamentVisibility.Private);
			var inviteOnly = SeedTournament(dbContext, "owner", "INVT2345", TournamentStatus.Open, TournamentVisibility.InviteOnly, 16);
			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetTournaments();

			var tournament = Assert.Single(Assert.IsAssignableFrom<List<Tournament>>(Assert.IsType<OkObjectResult>(result).Value));
			Assert.Equal(inviteOnly.ID, tournament.ID);
			Assert.Null(tournament.InviteCode);
			Assert.Equal(TournamentStatus.Open, tournament.Status);
			Assert.Equal(TournamentVisibility.InviteOnly, tournament.Visibility);
			Assert.Equal(16, tournament.MaxParticipants);
			Assert.Equal("owner", tournament.CreatorId);
			Assert.Equal("INVT2345", dbContext.Tournaments.AsNoTracking().Single(t => t.ID == inviteOnly.ID).InviteCode);
		}

		[Fact]
		public async Task GetActiveTournament_HidesInviteCode()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournament = SeedTournament(dbContext, "owner", "ACTV2345", TournamentStatus.InProgress);
			tournament.Active = true;
			dbContext.SaveChanges();
			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var active = Assert.IsType<Tournament>(Assert.IsType<OkObjectResult>(await controller.GetActiveTournament()).Value);

			Assert.Equal(TournamentStatus.InProgress, active.Status);
			Assert.Null(active.InviteCode);
		}

		[Fact]
		public async Task Get_ReturnsInviteCodeOnlyToOwnerOrAdmin()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournament = SeedTournament(dbContext, "owner", "PRIV2345");
			SetupAuthUser("owner");
			SetupAuthUser("other");
			SetupAuthUser("admin1", "admin");

			var anonymous = CreateController(dbContext);
			TestUtils.SetupControllerContext(anonymous, TestUtils.CreateUnauthenticatedUser());
			var anonymousView = Assert.IsType<Tournament>(Assert.IsType<OkObjectResult>(await anonymous.Get(tournament.ID)).Value);
			var otherView = Assert.IsType<Tournament>(Assert.IsType<OkObjectResult>(await CreateAuthenticatedController(dbContext, "other").Get(tournament.ID)).Value);
			var ownerView = Assert.IsType<Tournament>(Assert.IsType<OkObjectResult>(await CreateAuthenticatedController(dbContext, "owner").Get(tournament.ID)).Value);
			var adminView = Assert.IsType<Tournament>(Assert.IsType<OkObjectResult>(await CreateAuthenticatedController(dbContext, "admin1").Get(tournament.ID)).Value);

			Assert.Null(anonymousView.InviteCode);
			Assert.Null(otherView.InviteCode);
			Assert.Equal("PRIV2345", ownerView.InviteCode);
			Assert.Equal("PRIV2345", adminView.InviteCode);
		}

		[Fact]
		public void Tournament_SerializesTheClientContract()
		{
			var tournament = new Tournament
			{
				ID = Guid.NewGuid(), Name = "Cup", Game = Game.StarCraft2, Status = TournamentStatus.InProgress,
				Visibility = TournamentVisibility.InviteOnly, CreatorId = "owner", InviteCode = "ABCD2345", MaxParticipants = 8, PrizePool = "$100"
			};

			using var json = JsonDocument.Parse(JsonSerializer.Serialize(tournament, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
			var root = json.RootElement;

			Assert.Equal(tournament.ID.ToString(), root.GetProperty("id").GetString());
			Assert.Equal(1, root.GetProperty("game").GetInt32());
			Assert.Equal("in-progress", root.GetProperty("status").GetString());
			Assert.Equal("invite-only", root.GetProperty("visibility").GetString());
			Assert.Equal("owner", root.GetProperty("creatorId").GetString());
			Assert.Equal("ABCD2345", root.GetProperty("inviteCode").GetString());
			Assert.Equal(8, root.GetProperty("maxParticipants").GetInt32());
			Assert.Equal("$100", root.GetProperty("prizePool").GetString());
			Assert.False(root.TryGetProperty("acceptsParticipants", out _));
		}

		[Fact]
		public void TournamentViewModel_DeserializesTheClientPayload()
		{
			// What the tournament form sends for a new tournament
			const string payload = "{\"id\":\"\",\"name\":\"Cup\",\"game\":0,\"visibility\":\"invite-only\",\"startDate\":\"2026-07-01T00:00:00.000Z\",\"maxParticipants\":8,\"status\":\"draft\"}";

			var model = JsonSerializer.Deserialize<TournamentViewModel>(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

			Assert.Equal(Guid.Empty, model.ID);
			Assert.Equal("Cup", model.Name);
			Assert.Equal(Game.CSGO, model.Game);
			Assert.Equal(TournamentVisibility.InviteOnly, model.Visibility);
			Assert.Equal(TournamentStatus.Draft, model.Status);
			Assert.Equal(new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero), model.StartDate);
			Assert.Null(model.EndDate);
			Assert.Null(model.Active);
			Assert.Null(model.Logo);
			Assert.Equal(8, model.MaxParticipants);
		}

		[Theory]
		[InlineData(nameof(TournamentController.CreateTournament))]
		[InlineData(nameof(TournamentController.JoinTournament))]
		[InlineData(nameof(TournamentController.GetMyTournaments))]
		[InlineData(nameof(TournamentController.DeleteTournament))]
		public void UserTournamentEndpoints_RequireAuthenticatedUserButNoRole(string methodName)
		{
			var method = typeof(TournamentController).GetMethod(methodName);

			Assert.NotNull(method);
			Assert.NotEmpty(typeof(TournamentController).GetCustomAttributes(typeof(AuthorizeAttribute), false));
			Assert.Empty(method!.GetCustomAttributes(typeof(AuthorizeAttribute), false));
			Assert.Empty(method.GetCustomAttributes(typeof(AllowAnonymousAttribute), false));
		}

		#endregion

		#region Dota 2

		private static (Guid Alpha, Guid Beta) SeedDota2Teams(BellumGensDbContext dbContext)
		{
			var alpha = Guid.NewGuid();
			var beta = Guid.NewGuid();
			dbContext.CSGOTeams.Add(new CSGOTeam { TeamId = alpha, TeamName = "Alpha", CustomUrl = "alpha", SteamGroupId = "d1", Game = Game.Dota2 });
			dbContext.CSGOTeams.Add(new CSGOTeam { TeamId = beta, TeamName = "Beta", CustomUrl = "beta", SteamGroupId = "d2", Game = Game.Dota2 });
			return (alpha, beta);
		}

		[Fact]
		public async Task Register_Dota2_EmptyTeamId_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.Register(new TournamentApplication
			{
				TournamentId = Guid.NewGuid(), Game = Game.Dota2, CompanyId = "Acme", Email = NoSendEmail
			});

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentApplications);
		}

		[Fact]
		public async Task Register_Dota2_Success_SavesTheTeamRegistration()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var teamId = Guid.NewGuid();
			dbContext.CSGOTeams.Add(new CSGOTeam { TeamId = teamId, TeamName = "Dota Team", CustomUrl = "dota-team", Game = Game.Dota2 });
			dbContext.TeamMembers.Add(new TeamMember { TeamId = teamId, UserId = "user1", IsActive = true, IsAdmin = true });
			dbContext.SaveChanges();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.Register(new TournamentApplication
			{
				TournamentId = Guid.NewGuid(), Game = Game.Dota2, TeamId = teamId, CompanyId = "Acme", Email = NoSendEmail
			});

			Assert.IsType<OkObjectResult>(result);
			var persisted = Assert.Single(dbContext.TournamentApplications);
			Assert.Equal(Game.Dota2, persisted.Game);
			Assert.Equal(teamId, persisted.TeamId);
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public async Task Register_ATeamTheUserDoesNotAdmin_ReturnsBadRequest(bool isMember)
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var teamId = Guid.NewGuid();
			dbContext.CSGOTeams.Add(new CSGOTeam { TeamId = teamId, TeamName = "Dota Team", CustomUrl = "dota-team", Game = Game.Dota2 });
			dbContext.TeamMembers.Add(new TeamMember { TeamId = teamId, UserId = "owner", IsActive = true, IsAdmin = true });
			if (isMember)
			{
				dbContext.TeamMembers.Add(new TeamMember { TeamId = teamId, UserId = "user1", IsActive = true });
			}
			dbContext.SaveChanges();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.Register(new TournamentApplication
			{
				TournamentId = Guid.NewGuid(), Game = Game.Dota2, TeamId = teamId, CompanyId = "Acme", Email = NoSendEmail
			});

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentApplications);
		}

		[Fact]
		public async Task Register_TakesTheGameFromTheTournament()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			var teamId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "Dota", Game = Game.Dota2 });
			dbContext.CSGOTeams.Add(new CSGOTeam { TeamId = teamId, TeamName = "CS Team", CustomUrl = "cs-team", Game = Game.CSGO });
			dbContext.TeamMembers.Add(new TeamMember { TeamId = teamId, UserId = "user1", IsActive = true, IsAdmin = true });
			dbContext.SaveChanges();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			// The client claims a Counter-Strike registration, but the tournament is a Dota 2 one
			var result = await controller.Register(new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.CSGO, TeamId = teamId, CompanyId = "Acme", Email = NoSendEmail
			});

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentApplications);
		}

		[Theory]
		[InlineData(Game.Dota2, Game.CSGO)]
		[InlineData(Game.CSGO, Game.Dota2)]
		public async Task Register_TeamOfAnotherGame_ReturnsBadRequest(Game league, Game teamGame)
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var teamId = Guid.NewGuid();
			dbContext.CSGOTeams.Add(new CSGOTeam { TeamId = teamId, TeamName = "Team", CustomUrl = "team", Game = teamGame });
			dbContext.SaveChanges();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.Register(new TournamentApplication
			{
				TournamentId = Guid.NewGuid(), Game = league, TeamId = teamId, CompanyId = "Acme", Email = NoSendEmail
			});

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentApplications);
		}

		[Fact]
		public async Task Register_UnknownTeam_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.Register(new TournamentApplication
			{
				TournamentId = Guid.NewGuid(), Game = Game.Dota2, TeamId = Guid.NewGuid(), CompanyId = "Acme", Email = NoSendEmail
			});

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentApplications);
		}

		[Fact]
		public async Task Register_Dota2_DuplicateTeamInSameTournament_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			var teamId = Guid.NewGuid();
			dbContext.TournamentApplications.Add(new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.Dota2, TeamId = teamId, Email = "a@b.com", UserId = "other"
			});
			dbContext.SaveChanges();
			SetupAuthUser("user1");
			var controller = CreateAuthenticatedController(dbContext, "user1");

			var result = await controller.Register(new TournamentApplication
			{
				TournamentId = tournamentId, Game = Game.Dota2, TeamId = teamId, CompanyId = "Acme", Email = NoSendEmail
			});

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Single(dbContext.TournamentApplications);
		}

		[Fact]
		public async Task GetDota2Registrations_ReturnsTheTeamsWithTheirSeriesRecord()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "Dota", Game = Game.Dota2 });
			dbContext.TournamentApplications.Add(new TournamentApplication { TournamentId = tournamentId, Game = Game.Dota2, TeamId = alpha, Email = "a@b.com", UserId = "u1" });
			dbContext.TournamentApplications.Add(new TournamentApplication { TournamentId = tournamentId, Game = Game.Dota2, TeamId = beta, Email = "b@b.com", UserId = "u2" });
			dbContext.TournamentApplications.Add(new TournamentApplication { TournamentId = tournamentId, Game = Game.Dota2, TeamId = Guid.NewGuid(), Email = "c@b.com", UserId = "u3", State = TournamentApplicationState.Banned });
			dbContext.TournamentApplications.Add(new TournamentApplication { TournamentId = tournamentId, Game = Game.CSGO, TeamId = Guid.NewGuid(), Email = "d@b.com", UserId = "u4" });
			// Alpha wins 2-0, the second series is drawn 1-1 and the third hasn't been played yet
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { TournamentId = tournamentId, Team1Id = alpha, Team2Id = beta, Team1Points = 2, Team2Points = 0 });
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { TournamentId = tournamentId, Team1Id = beta, Team2Id = alpha, Team1Points = 1, Team2Points = 1 });
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { TournamentId = tournamentId, Team1Id = alpha, Team2Id = beta });
			dbContext.SaveChanges();
			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetDota2Registrations(tournamentId);

			var participants = Assert.IsAssignableFrom<List<TournamentDota2Participant>>(Assert.IsType<OkObjectResult>(result).Value);
			Assert.Equal(2, participants.Count);
			var first = participants.Single(p => p.TeamId == alpha);
			Assert.Equal("Alpha", first.Team!.TeamName);
			Assert.Equal((2, 1, 0, 1), (first.Matches, first.Wins, first.Losses, first.Draws));
			Assert.Equal(3, first.TeamPoints);
			Assert.Equal(2, first.GameDifference);
			var second = participants.Single(p => p.TeamId == beta);
			Assert.Equal((2, 0, 1, 1), (second.Matches, second.Wins, second.Losses, second.Draws));
			Assert.Equal(1, second.TeamPoints);
			Assert.Equal(-2, second.GameDifference);
		}

		[Fact]
		public async Task GetDota2Groups_RanksTheTeamsByGamesWonThenGameDifference()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			var groupId = Guid.NewGuid();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var alphaApp = new TournamentApplication { Id = Guid.NewGuid(), TournamentId = tournamentId, Game = Game.Dota2, TeamId = alpha, Email = "a@b.com", UserId = "u1" };
			var betaApp = new TournamentApplication { Id = Guid.NewGuid(), TournamentId = tournamentId, Game = Game.Dota2, TeamId = beta, Email = "b@b.com", UserId = "u2" };
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "Dota", Game = Game.Dota2 });
			dbContext.TournamentApplications.AddRange(alphaApp, betaApp);
			dbContext.TournamentDota2Groups.Add(new TournamentDota2Group { Id = groupId, Name = "Group A", TournamentId = tournamentId });
			dbContext.TournamentGroupParticipants.Add(new TournamentGroupParticipant { TournamentGroupId = groupId, TournamentApplicationId = alphaApp.Id });
			dbContext.TournamentGroupParticipants.Add(new TournamentGroupParticipant { TournamentGroupId = groupId, TournamentApplicationId = betaApp.Id });
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { TournamentId = tournamentId, GroupId = groupId, Team1Id = alpha, Team2Id = beta, Team1Points = 0, Team2Points = 2 });
			dbContext.SaveChanges();
			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetDota2Groups(tournamentId);

			var groups = Assert.IsAssignableFrom<List<TournamentDota2Group>>(Assert.IsType<OkObjectResult>(result).Value);
			var group = Assert.Single(groups);
			Assert.Equal(new Guid?[] { beta, alpha }, group.PublicParticipants.Select(p => p.TeamId));
		}

		[Fact]
		public async Task GetTotalRegistrationsCount_CountsDota2Registrations()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "Dota", Game = Game.Dota2 });
			dbContext.TournamentApplications.Add(new TournamentApplication { TournamentId = tournamentId, Game = Game.Dota2, TeamId = Guid.NewGuid(), Email = "a@b.com", UserId = "u1" });
			dbContext.SaveChanges();
			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetTotalRegistrationsCount(tournamentId);

			var counts = Assert.IsAssignableFrom<List<RegistrationCountViewModel>>(Assert.IsType<OkObjectResult>(result).Value);
			Assert.Equal(1, counts.Single(c => c.game == Game.Dota2).count);
		}

		[Fact]
		public async Task SubmitDota2Group_New_AssignsActiveTournamentAndSaves()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var activeId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = activeId, Name = "Current", Active = true });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitDota2Group(null, new TournamentDota2Group { Name = "Group A" });

			Assert.Equal(activeId, Assert.IsType<TournamentDota2Group>(Assert.IsType<OkObjectResult>(result).Value).TournamentId);
			var persisted = Assert.Single(dbContext.TournamentDota2Groups);
			Assert.Equal("Group A", persisted.Name);
			Assert.Equal(activeId, persisted.TournamentId);
		}

		[Fact]
		public async Task SubmitDota2Group_New_AddsTheGroupToTheSelectedTournament()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var activeId = Guid.NewGuid();
			var dota2Id = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = activeId, Name = "Current", Active = true });
			dbContext.Tournaments.Add(new Tournament { ID = dota2Id, Name = "Dota", Game = Game.Dota2 });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitDota2Group(null, new TournamentDota2Group { Name = "Group A", TournamentId = dota2Id });

			Assert.Equal(dota2Id, Assert.IsType<TournamentDota2Group>(Assert.IsType<OkObjectResult>(result).Value).TournamentId);
			Assert.Equal(dota2Id, Assert.Single(dbContext.TournamentDota2Groups).TournamentId);
		}

		[Fact]
		public async Task SubmitDota2Group_New_ForAMissingTournament_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			dbContext.Tournaments.Add(new Tournament { ID = Guid.NewGuid(), Name = "Current", Active = true });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitDota2Group(null, new TournamentDota2Group { Name = "Group A", TournamentId = Guid.NewGuid() });

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentDota2Groups);
		}

		[Fact]
		public async Task SubmitDota2Group_Existing_RenamesTheGroupAndKeepsItsTournament()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var groupId = Guid.NewGuid();
			var tournamentId = Guid.NewGuid();
			dbContext.TournamentDota2Groups.Add(new TournamentDota2Group { Id = groupId, Name = "Old", TournamentId = tournamentId });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitDota2Group(groupId, new TournamentDota2Group { Name = "New" });

			Assert.IsType<OkObjectResult>(result);
			var persisted = Assert.Single(dbContext.TournamentDota2Groups);
			Assert.Equal("New", persisted.Name);
			Assert.Equal(tournamentId, persisted.TournamentId);
		}

		[Fact]
		public async Task DeleteGroup_Dota2GroupFound_ReturnsOk()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var groupId = Guid.NewGuid();
			dbContext.TournamentDota2Groups.Add(new TournamentDota2Group { Id = groupId, Name = "Group A", TournamentId = Guid.NewGuid() });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.DeleteGroup(groupId);

			Assert.IsType<OkResult>(result);
			Assert.Empty(dbContext.TournamentDota2Groups);
		}

		[Fact]
		public async Task DeleteGroup_Dota2GroupWithSeries_KeepsTheSeriesOutsideTheGroup()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var groupId = Guid.NewGuid();
			var tournamentId = Guid.NewGuid();
			dbContext.TournamentDota2Groups.Add(new TournamentDota2Group { Id = groupId, Name = "Group A", TournamentId = tournamentId });
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { TournamentId = tournamentId, GroupId = groupId, Team1Id = alpha, Team2Id = beta, Team1Points = 2 });
			dbContext.SaveChanges();
			dbContext.ChangeTracker.Clear();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.DeleteGroup(groupId);

			Assert.IsType<OkResult>(result);
			Assert.Empty(dbContext.TournamentDota2Groups);
			var match = Assert.Single(dbContext.TournamentDota2Matches);
			Assert.Null(match.GroupId);
			Assert.Equal(tournamentId, match.TournamentId);
			Assert.Equal(2, match.Team1Points);
		}

		[Fact]
		public async Task SubmitDota2Group_New_InATournamentOfAnotherGame_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var csId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = csId, Name = "CS", Game = Game.CSGO });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitDota2Group(null, new TournamentDota2Group { Name = "Group A", TournamentId = csId });

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentDota2Groups);
		}

		[Fact]
		public async Task AddToGroup_Dota2Group_AddsParticipant()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var groupId = Guid.NewGuid();
			var applicationId = Guid.NewGuid();
			dbContext.TournamentDota2Groups.Add(new TournamentDota2Group { Id = groupId, Name = "Group A", TournamentId = Guid.NewGuid() });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.AddToGroup(groupId, new TournamentApplication { Id = applicationId });

			Assert.IsType<OkResult>(result);
			var participant = Assert.Single(dbContext.TournamentGroupParticipants);
			Assert.Equal((groupId, applicationId), (participant.TournamentGroupId, participant.TournamentApplicationId));
		}

		[Fact]
		public async Task GetDota2Matches_WithTournamentIdFilter_ReturnsTheMatchesWithTeamsAndGames()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournamentId = Guid.NewGuid();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var match = new TournamentDota2Match { TournamentId = tournamentId, Team1Id = alpha, Team2Id = beta, Team1Points = 1 };
			match.Games.Add(new Dota2MatchGame { GameNumber = 1, RadiantTeamId = alpha, WinnerTeamId = alpha, SteamMatchId = 8000000001 });
			dbContext.TournamentDota2Matches.Add(match);
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { TournamentId = Guid.NewGuid(), Team1Id = alpha, Team2Id = beta });
			dbContext.SaveChanges();
			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetDota2Matches(tournamentId);

			var matches = Assert.IsAssignableFrom<List<TournamentDota2Match>>(Assert.IsType<OkObjectResult>(result).Value);
			var returned = Assert.Single(matches);
			Assert.Equal("Alpha", returned.Team1Summary!.TeamName);
			Assert.Equal("Beta", returned.Team2Summary!.TeamName);
			Assert.Equal(8000000001, Assert.Single(returned.Games).SteamMatchId);
		}

		[Fact]
		public async Task GetDota2Matches_WithoutATournamentId_ReturnsTheActiveTournamentsSeries()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var activeId = Guid.NewGuid();
			var pastId = Guid.NewGuid();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			dbContext.Tournaments.Add(new Tournament { ID = activeId, Name = "Current", Active = true, Game = Game.Dota2 });
			dbContext.Tournaments.Add(new Tournament { ID = pastId, Name = "Past", Game = Game.Dota2 });
			var current = new TournamentDota2Match { TournamentId = activeId, Team1Id = alpha, Team2Id = beta };
			dbContext.TournamentDota2Matches.Add(current);
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { TournamentId = pastId, Team1Id = alpha, Team2Id = beta });
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { Team1Id = alpha, Team2Id = beta });
			dbContext.SaveChanges();
			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			var result = await controller.GetDota2Matches();

			var matches = Assert.IsAssignableFrom<List<TournamentDota2Match>>(Assert.IsType<OkObjectResult>(result).Value);
			Assert.Equal(current.Id, Assert.Single(matches).Id);
		}

		[Fact]
		public async Task GetDota2Match_NotFound_ReturnsNotFound()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var controller = CreateController(dbContext);
			TestUtils.SetupControllerContext(controller, TestUtils.CreateUnauthenticatedUser());

			Assert.IsType<NotFoundResult>(await controller.GetDota2Match(Guid.NewGuid()));
		}

		[Fact]
		public async Task SubmitDota2Match_New_SavesTheSeriesWithItsGamesAndLoadsTheTeams()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "Dota", Game = Game.Dota2 });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var match = new TournamentDota2Match { TournamentId = tournamentId, Team1Id = alpha, Team2Id = beta, Team1Points = 2, Team2Points = 1 };
			match.Games.Add(new Dota2MatchGame { GameNumber = 1, RadiantTeamId = alpha, WinnerTeamId = alpha });
			match.Games.Add(new Dota2MatchGame { GameNumber = 2, RadiantTeamId = beta, WinnerTeamId = beta });
			match.Games.Add(new Dota2MatchGame { GameNumber = 3, RadiantTeamId = alpha, WinnerTeamId = alpha, SteamMatchId = 8000000003 });
			var result = await controller.SubmitDota2Match(null, match);

			var returned = Assert.IsType<TournamentDota2Match>(Assert.IsType<OkObjectResult>(result).Value);
			Assert.Equal("Alpha", returned.Team1!.TeamName);
			Assert.Equal("Beta", returned.Team2!.TeamName);
			Assert.Equal(alpha, returned.WinnerTeamId);
			var persisted = Assert.Single(dbContext.TournamentDota2Matches);
			Assert.Equal(tournamentId, persisted.TournamentId);
			Assert.Equal(3, dbContext.Dota2MatchGames.Count());
			Assert.All(dbContext.Dota2MatchGames, g => Assert.Equal(persisted.Id, g.Dota2MatchId));
		}

		[Fact]
		public async Task SubmitDota2Match_New_WithoutATournament_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitDota2Match(null, new TournamentDota2Match { Team1Id = alpha, Team2Id = beta });

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentDota2Matches);
		}

		[Fact]
		public async Task SubmitDota2Match_New_InAGroup_TakesTheTournamentOfTheGroup()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var tournamentId = Guid.NewGuid();
			var groupId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "Dota", Game = Game.Dota2 });
			dbContext.TournamentDota2Groups.Add(new TournamentDota2Group { Id = groupId, Name = "Group A", TournamentId = tournamentId });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitDota2Match(null, new TournamentDota2Match { GroupId = groupId, Team1Id = alpha, Team2Id = beta });

			Assert.IsType<OkObjectResult>(result);
			Assert.Equal(tournamentId, Assert.Single(dbContext.TournamentDota2Matches).TournamentId);
		}

		[Fact]
		public async Task SubmitDota2Match_Existing_KeepsItsTournamentWhenTheClientLeavesItOut()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var tournamentId = Guid.NewGuid();
			var matchId = Guid.NewGuid();
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { Id = matchId, TournamentId = tournamentId, Team1Id = alpha, Team2Id = beta });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			await controller.SubmitDota2Match(matchId, new TournamentDota2Match { Id = matchId, Team1Id = alpha, Team2Id = beta, VideoLink = "https://video" });

			Assert.Equal(tournamentId, Assert.Single(dbContext.TournamentDota2Matches).TournamentId);
		}

		[Fact]
		public async Task SubmitDota2Match_WithGames_TakesTheScoreFromTheGameWinners()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "Dota", Game = Game.Dota2 });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			// The typed score disagrees with the games
			var match = new TournamentDota2Match { TournamentId = tournamentId, Team1Id = alpha, Team2Id = beta, Team1Points = 2, Team2Points = 0 };
			match.Games.Add(new Dota2MatchGame { GameNumber = 1, WinnerTeamId = alpha });
			match.Games.Add(new Dota2MatchGame { GameNumber = 2, WinnerTeamId = beta });
			match.Games.Add(new Dota2MatchGame { GameNumber = 3 });
			var result = await controller.SubmitDota2Match(null, match);

			var returned = Assert.IsType<TournamentDota2Match>(Assert.IsType<OkObjectResult>(result).Value);
			Assert.Equal((1, 1), (returned.Team1Points, returned.Team2Points));
			var persisted = Assert.Single(dbContext.TournamentDota2Matches);
			Assert.Equal((1, 1), (persisted.Team1Points, persisted.Team2Points));
		}

		[Fact]
		public async Task SubmitDota2Match_WithoutGames_KeepsTheEnteredScore()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "Dota", Game = Game.Dota2 });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			await controller.SubmitDota2Match(null, new TournamentDota2Match { TournamentId = tournamentId, Team1Id = alpha, Team2Id = beta, Team1Points = 2, NoShow = true });

			var persisted = Assert.Single(dbContext.TournamentDota2Matches);
			Assert.Equal((2, 0), (persisted.Team1Points, persisted.Team2Points));
		}

		[Fact]
		public async Task SubmitDota2Match_Existing_UpdatesTheSeriesAndItsGames()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var matchId = Guid.NewGuid();
			var gameId = Guid.NewGuid();
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { Id = matchId, Team1Id = alpha, Team2Id = beta });
			dbContext.Dota2MatchGames.Add(new Dota2MatchGame { Id = gameId, Dota2MatchId = matchId, GameNumber = 1 });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var update = new TournamentDota2Match { Id = matchId, Team1Id = alpha, Team2Id = beta, Team1Points = 0, Team2Points = 2, VideoLink = "https://video" };
			update.Games.Add(new Dota2MatchGame { Id = gameId, GameNumber = 1, RadiantTeamId = alpha, WinnerTeamId = beta });
			update.Games.Add(new Dota2MatchGame { GameNumber = 2, RadiantTeamId = beta, WinnerTeamId = beta });
			var result = await controller.SubmitDota2Match(matchId, update);

			Assert.Equal(matchId, Assert.IsType<TournamentDota2Match>(Assert.IsType<OkObjectResult>(result).Value).Id);
			var persisted = Assert.Single(dbContext.TournamentDota2Matches);
			Assert.Equal(2, persisted.Team2Points);
			Assert.Equal("https://video", persisted.VideoLink);
			Assert.Equal(2, dbContext.Dota2MatchGames.Count());
			Assert.Equal(beta, dbContext.Dota2MatchGames.Find(gameId)!.WinnerTeamId);
			Assert.All(dbContext.Dota2MatchGames, g => Assert.Equal(matchId, g.Dota2MatchId));
		}

		[Fact]
		public async Task SubmitDota2Match_WithTheSameTeamTwice_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var team = Guid.NewGuid();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitDota2Match(null, new TournamentDota2Match { Team1Id = team, Team2Id = team });

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentDota2Matches);
		}

		[Fact]
		public async Task SubmitDota2Match_WithAGameWonByAnotherTeam_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var match = new TournamentDota2Match { Team1Id = alpha, Team2Id = beta };
			match.Games.Add(new Dota2MatchGame { GameNumber = 1, WinnerTeamId = Guid.NewGuid() });
			var result = await controller.SubmitDota2Match(null, match);

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentDota2Matches);
			Assert.Empty(dbContext.Dota2MatchGames);
		}

		[Fact]
		public async Task DeleteDota2Match_Found_RemovesTheMatchAndItsGames()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var matchId = Guid.NewGuid();
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { Id = matchId, Team1Id = Guid.NewGuid(), Team2Id = Guid.NewGuid() });
			dbContext.Dota2MatchGames.Add(new Dota2MatchGame { Dota2MatchId = matchId, GameNumber = 1 });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.DeleteDota2Match(matchId);

			Assert.IsType<OkObjectResult>(result);
			Assert.Empty(dbContext.TournamentDota2Matches);
			Assert.Empty(dbContext.Dota2MatchGames);
		}

		[Fact]
		public async Task DeleteDota2Match_NotFound_ReturnsNotFound()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			Assert.IsType<NotFoundResult>(await controller.DeleteDota2Match(Guid.NewGuid()));
		}

		[Fact]
		public async Task SubmitDota2MatchGame_New_AddsTheGame()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var matchId = Guid.NewGuid();
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { Id = matchId, Team1Id = alpha, Team2Id = beta });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitDota2MatchGame(null, new Dota2MatchGame { Dota2MatchId = matchId, GameNumber = 1, RadiantTeamId = beta, WinnerTeamId = alpha });

			Assert.IsType<OkObjectResult>(result);
			var game = Assert.Single(dbContext.Dota2MatchGames);
			Assert.Equal((matchId, beta, alpha), (game.Dota2MatchId, game.RadiantTeamId, game.WinnerTeamId));
		}

		[Fact]
		public async Task SubmitDota2MatchGame_Existing_UpdatesTheGame()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var matchId = Guid.NewGuid();
			var gameId = Guid.NewGuid();
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { Id = matchId, Team1Id = alpha, Team2Id = beta });
			dbContext.Dota2MatchGames.Add(new Dota2MatchGame { Id = gameId, Dota2MatchId = matchId, GameNumber = 1 });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitDota2MatchGame(gameId, new Dota2MatchGame { Dota2MatchId = matchId, GameNumber = 1, WinnerTeamId = beta, SteamMatchId = 8000000009 });

			Assert.IsType<OkObjectResult>(result);
			var game = Assert.Single(dbContext.Dota2MatchGames);
			Assert.Equal(beta, game.WinnerTeamId);
			Assert.Equal(8000000009, game.SteamMatchId);
		}

		[Fact]
		public async Task SubmitDota2MatchGame_ForAMissingMatch_ReturnsNotFound()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitDota2MatchGame(null, new Dota2MatchGame { Dota2MatchId = Guid.NewGuid(), GameNumber = 1 });

			Assert.IsType<NotFoundObjectResult>(result);
			Assert.Empty(dbContext.Dota2MatchGames);
		}

		[Fact]
		public async Task SubmitDota2MatchGame_WithARadiantTeamOutsideTheMatch_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var matchId = Guid.NewGuid();
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { Id = matchId, Team1Id = alpha, Team2Id = beta });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitDota2MatchGame(null, new Dota2MatchGame { Dota2MatchId = matchId, GameNumber = 1, RadiantTeamId = Guid.NewGuid() });

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.Dota2MatchGames);
		}

		[Fact]
		public async Task DeleteDota2MatchGame_Found_RemovesTheGame()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var gameId = Guid.NewGuid();
			dbContext.Dota2MatchGames.Add(new Dota2MatchGame { Id = gameId, Dota2MatchId = Guid.NewGuid(), GameNumber = 1 });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			Assert.IsType<OkObjectResult>(await controller.DeleteDota2MatchGame(gameId));
			Assert.Empty(dbContext.Dota2MatchGames);
		}

		[Fact]
		public async Task DeleteDota2MatchGame_UpdatesTheScoreOfTheSeries()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var matchId = Guid.NewGuid();
			var gameId = Guid.NewGuid();
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { Id = matchId, Team1Id = alpha, Team2Id = beta, Team1Points = 1, Team2Points = 1 });
			dbContext.Dota2MatchGames.Add(new Dota2MatchGame { Id = gameId, Dota2MatchId = matchId, GameNumber = 1, WinnerTeamId = alpha });
			dbContext.Dota2MatchGames.Add(new Dota2MatchGame { Dota2MatchId = matchId, GameNumber = 2, WinnerTeamId = beta });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			await controller.DeleteDota2MatchGame(gameId);

			var match = Assert.Single(dbContext.TournamentDota2Matches);
			Assert.Equal((0, 1), (match.Team1Points, match.Team2Points));
		}

		[Fact]
		public async Task DeleteDota2MatchGame_LastGame_ClearsTheScore()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var matchId = Guid.NewGuid();
			var gameId = Guid.NewGuid();
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { Id = matchId, Team1Id = alpha, Team2Id = beta, Team1Points = 1 });
			dbContext.Dota2MatchGames.Add(new Dota2MatchGame { Id = gameId, Dota2MatchId = matchId, GameNumber = 1, WinnerTeamId = alpha });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			await controller.DeleteDota2MatchGame(gameId);

			var match = Assert.Single(dbContext.TournamentDota2Matches);
			Assert.Equal((0, 0), (match.Team1Points, match.Team2Points));
		}

		[Fact]
		public async Task DeleteDota2MatchGame_UndecidedGame_KeepsTheEnteredScore()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var matchId = Guid.NewGuid();
			var gameId = Guid.NewGuid();
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { Id = matchId, Team1Id = alpha, Team2Id = beta, Team1Points = 1, NoShow = true });
			dbContext.Dota2MatchGames.Add(new Dota2MatchGame { Id = gameId, Dota2MatchId = matchId, GameNumber = 1 });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			await controller.DeleteDota2MatchGame(gameId);

			var match = Assert.Single(dbContext.TournamentDota2Matches);
			Assert.Equal((1, 0), (match.Team1Points, match.Team2Points));
		}

		[Fact]
		public async Task SubmitDota2MatchGame_WithoutAWinner_KeepsTheEnteredScore()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var matchId = Guid.NewGuid();
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { Id = matchId, Team1Id = alpha, Team2Id = beta, Team1Points = 1, NoShow = true });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitDota2MatchGame(null, new Dota2MatchGame { Dota2MatchId = matchId, GameNumber = 1, SteamMatchId = 8000000001 });

			Assert.IsType<OkObjectResult>(result);
			var match = Assert.Single(dbContext.TournamentDota2Matches);
			Assert.Equal((1, 0), (match.Team1Points, match.Team2Points));
		}

		[Fact]
		public async Task SubmitDota2MatchGame_ClearingTheLastWinner_ClearsTheScore()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var matchId = Guid.NewGuid();
			var gameId = Guid.NewGuid();
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { Id = matchId, Team1Id = alpha, Team2Id = beta, Team1Points = 1 });
			dbContext.Dota2MatchGames.Add(new Dota2MatchGame { Id = gameId, Dota2MatchId = matchId, GameNumber = 1, WinnerTeamId = alpha });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitDota2MatchGame(gameId, new Dota2MatchGame { Dota2MatchId = matchId, GameNumber = 1 });

			Assert.IsType<OkObjectResult>(result);
			var match = Assert.Single(dbContext.TournamentDota2Matches);
			Assert.Equal((0, 0), (match.Team1Points, match.Team2Points));
		}

		[Fact]
		public async Task SubmitDota2Match_WithGamesWithoutAWinner_KeepsTheEnteredScore()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "Dota", Game = Game.Dota2 });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var match = new TournamentDota2Match { TournamentId = tournamentId, Team1Id = alpha, Team2Id = beta, Team1Points = 1, NoShow = true };
			match.Games.Add(new Dota2MatchGame { GameNumber = 1, SteamMatchId = 8000000001 });
			match.Games.Add(new Dota2MatchGame { GameNumber = 2, SteamMatchId = 8000000002 });
			var result = await controller.SubmitDota2Match(null, match);

			Assert.IsType<OkObjectResult>(result);
			var persisted = Assert.Single(dbContext.TournamentDota2Matches);
			Assert.Equal((1, 0), (persisted.Team1Points, persisted.Team2Points));
		}

		[Fact]
		public async Task SubmitDota2Match_ChangingATeamThatStoredGamesName_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var gamma = Guid.NewGuid();
			dbContext.CSGOTeams.Add(new CSGOTeam { TeamId = gamma, TeamName = "Gamma", CustomUrl = "gamma", SteamGroupId = "d3", Game = Game.Dota2 });
			var tournamentId = Guid.NewGuid();
			var matchId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "Dota", Game = Game.Dota2 });
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { Id = matchId, TournamentId = tournamentId, Team1Id = alpha, Team2Id = beta, Team2Points = 2 });
			dbContext.Dota2MatchGames.Add(new Dota2MatchGame { Dota2MatchId = matchId, GameNumber = 1, WinnerTeamId = beta });
			dbContext.Dota2MatchGames.Add(new Dota2MatchGame { Dota2MatchId = matchId, GameNumber = 2, RadiantTeamId = beta, WinnerTeamId = beta });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitDota2Match(matchId, new TournamentDota2Match { Id = matchId, TournamentId = tournamentId, Team1Id = alpha, Team2Id = gamma });

			Assert.IsType<BadRequestObjectResult>(result);
			dbContext.ChangeTracker.Clear();
			var persisted = Assert.Single(dbContext.TournamentDota2Matches);
			Assert.Equal(beta, persisted.Team2Id);
			Assert.Equal((0, 2), (persisted.Team1Points, persisted.Team2Points));
		}

		[Fact]
		public async Task SubmitDota2Match_ChangingATeamAlongWithItsGames_SavesTheNewScore()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var gamma = Guid.NewGuid();
			dbContext.CSGOTeams.Add(new CSGOTeam { TeamId = gamma, TeamName = "Gamma", CustomUrl = "gamma", SteamGroupId = "d3", Game = Game.Dota2 });
			var tournamentId = Guid.NewGuid();
			var matchId = Guid.NewGuid();
			var gameId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "Dota", Game = Game.Dota2 });
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { Id = matchId, TournamentId = tournamentId, Team1Id = alpha, Team2Id = beta, Team2Points = 1 });
			dbContext.Dota2MatchGames.Add(new Dota2MatchGame { Id = gameId, Dota2MatchId = matchId, GameNumber = 1, RadiantTeamId = beta, WinnerTeamId = beta });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var update = new TournamentDota2Match { Id = matchId, TournamentId = tournamentId, Team1Id = alpha, Team2Id = gamma };
			update.Games.Add(new Dota2MatchGame { Id = gameId, GameNumber = 1, RadiantTeamId = gamma, WinnerTeamId = gamma });
			var result = await controller.SubmitDota2Match(matchId, update);

			Assert.IsType<OkObjectResult>(result);
			var persisted = Assert.Single(dbContext.TournamentDota2Matches);
			Assert.Equal(gamma, persisted.Team2Id);
			Assert.Equal((0, 1), (persisted.Team1Points, persisted.Team2Points));
		}

		[Fact]
		public async Task SubmitDota2Match_WithATeamOfAnotherGame_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, _) = SeedDota2Teams(dbContext);
			var csTeam = Guid.NewGuid();
			dbContext.CSGOTeams.Add(new CSGOTeam { TeamId = csTeam, TeamName = "CS", CustomUrl = "cs", SteamGroupId = "c1", Game = Game.CSGO });
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "Dota", Game = Game.Dota2 });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitDota2Match(null, new TournamentDota2Match { TournamentId = tournamentId, Team1Id = alpha, Team2Id = csTeam });

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentDota2Matches);
		}

		[Fact]
		public async Task SubmitDota2Match_InATournamentOfAnotherGame_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "CS", Game = Game.CSGO });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitDota2Match(null, new TournamentDota2Match { TournamentId = tournamentId, Team1Id = alpha, Team2Id = beta });

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentDota2Matches);
		}

		[Fact]
		public async Task SubmitDota2Match_InAMultiGameLeague_Saves()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var tournamentId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "League" });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitDota2Match(null, new TournamentDota2Match { TournamentId = tournamentId, Team1Id = alpha, Team2Id = beta });

			Assert.IsType<OkObjectResult>(result);
			Assert.Single(dbContext.TournamentDota2Matches);
		}

		[Fact]
		public async Task SubmitDota2Match_InAGroupOfAnotherTournament_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var tournamentId = Guid.NewGuid();
			var otherId = Guid.NewGuid();
			var groupId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "Dota", Game = Game.Dota2 });
			dbContext.Tournaments.Add(new Tournament { ID = otherId, Name = "Other Dota", Game = Game.Dota2 });
			dbContext.TournamentDota2Groups.Add(new TournamentDota2Group { Id = groupId, Name = "Group A", TournamentId = otherId });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitDota2Match(null, new TournamentDota2Match { TournamentId = tournamentId, GroupId = groupId, Team1Id = alpha, Team2Id = beta });

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentDota2Matches);
		}

		[Fact]
		public async Task SubmitDota2Match_InAGroupOfAnotherGame_ReturnsBadRequest()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var (alpha, beta) = SeedDota2Teams(dbContext);
			var tournamentId = Guid.NewGuid();
			var groupId = Guid.NewGuid();
			dbContext.Tournaments.Add(new Tournament { ID = tournamentId, Name = "League" });
			dbContext.TournamentCSGOGroups.Add(new TournamentCSGOGroup { Id = groupId, Name = "CS Group", TournamentId = tournamentId });
			dbContext.SaveChanges();
			var controller = CreateAuthenticatedController(dbContext, "admin1");

			var result = await controller.SubmitDota2Match(null, new TournamentDota2Match { TournamentId = tournamentId, GroupId = groupId, Team1Id = alpha, Team2Id = beta });

			Assert.IsType<BadRequestObjectResult>(result);
			Assert.Empty(dbContext.TournamentDota2Matches);
		}

		[Fact]
		public async Task DeleteTournament_RemovesItsDota2Matches()
		{
			using var dbContext = TestUtils.CreateInMemoryDbContext();
			var tournament = SeedTournament(dbContext, "owner");
			var other = SeedTournament(dbContext, "owner");
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { TournamentId = tournament.ID, Team1Id = Guid.NewGuid(), Team2Id = Guid.NewGuid() });
			dbContext.TournamentDota2Matches.Add(new TournamentDota2Match { TournamentId = other.ID, Team1Id = Guid.NewGuid(), Team2Id = Guid.NewGuid() });
			dbContext.SaveChanges();
			SetupAuthUser("owner");
			var controller = CreateAuthenticatedController(dbContext, "owner");

			Assert.IsType<OkObjectResult>(await controller.DeleteTournament(tournament.ID));
			Assert.Equal(other.ID, Assert.Single(dbContext.TournamentDota2Matches).TournamentId);
		}

		[Theory]
		[InlineData(nameof(TournamentController.SubmitDota2Group))]
		[InlineData(nameof(TournamentController.SubmitDota2Match))]
		[InlineData(nameof(TournamentController.DeleteDota2Match))]
		[InlineData(nameof(TournamentController.SubmitDota2MatchGame))]
		[InlineData(nameof(TournamentController.DeleteDota2MatchGame))]
		public void Dota2ManagementEndpoints_RequireAnEventAdmin(string methodName)
		{
			var authorize = typeof(TournamentController).GetMethod(methodName)!
				.GetCustomAttributes(typeof(AuthorizeAttribute), false).Cast<AuthorizeAttribute>().Single();

			Assert.Equal("admin, event-admin", authorize.Roles);
		}

		[Theory]
		[InlineData(nameof(TournamentController.GetDota2Registrations))]
		[InlineData(nameof(TournamentController.GetDota2Groups))]
		[InlineData(nameof(TournamentController.GetDota2Matches))]
		[InlineData(nameof(TournamentController.GetDota2Match))]
		public void Dota2ReadEndpoints_AllowAnonymous(string methodName)
		{
			Assert.NotEmpty(typeof(TournamentController).GetMethod(methodName)!.GetCustomAttributes(typeof(AllowAnonymousAttribute), false));
		}

		#endregion
	}
}
