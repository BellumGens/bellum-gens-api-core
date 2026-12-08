using BellumGens.Api.Core.Localization;
using BellumGens.Api.Core.Models;
using BellumGens.Api.Core.Models.Extensions;
using BellumGens.Api.Core.Providers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BellumGens.Api.Controllers
{
	[ApiController]
	[Route("api/[controller]")]
	public class BaseController : ControllerBase
	{
		protected readonly IEmailService _sender;
		protected readonly BellumGensDbContext _dbContext;
		protected readonly UserManager<ApplicationUser> _userManager;
		protected readonly RoleManager<IdentityRole> _roleManager;
		protected readonly SignInManager<ApplicationUser> _signInManager;
		protected readonly ILogger<BaseController> _logger;

		public BaseController(UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager, SignInManager<ApplicationUser> signInManager, IEmailService sender, BellumGensDbContext context, ILogger<BaseController> logger)
		{
			_userManager = userManager;
			_roleManager = roleManager;
			_signInManager = signInManager;
			_sender = sender;
			_dbContext = context;
			_logger = logger;
		}

		protected async Task<ApplicationUser> GetAuthUser()
		{
			return User.Identity.IsAuthenticated ? await _userManager.FindByIdAsync(User.GetResolvedUserId()) : null;
		}

		protected async Task<bool> UserIsInRole(string role)
		{
			ApplicationUser user = await GetAuthUser();
			return user != null && await _userManager.IsInRoleAsync(user, role);
		}

		protected async Task<bool> UserIsTeamAdmin(Guid? teamId)
		{
			ApplicationUser user = await GetAuthUser();
			if (user == null)
			{
				return false;
			}
			TeamMember member = await _dbContext.TeamMembers.FindAsync(teamId, user.Id);
			return member != null ? member.IsAdmin : false;
		}

		protected async Task<bool> UserIsTeamEditor(Guid teamId)
		{
			ApplicationUser user = await GetAuthUser();
			if (user == null)
			{
				return false;
			}
			TeamMember member = await _dbContext.TeamMembers.FindAsync(teamId, user.Id);
			return member != null ? member.IsEditor || member.IsAdmin : false;
		}

		protected async Task<bool> UserIsTeamMember(Guid teamId)
		{
			ApplicationUser user = await GetAuthUser();
			if (user == null)
			{
				return false;
			}
			TeamMember member = await _dbContext.TeamMembers.FindAsync(teamId, user.Id);
			return member != null;
		}

		protected async Task<CSGOTeam> ResolveTeam(string teamId)
		{
			Guid.TryParse(teamId, out Guid id);
			return await _dbContext.CSGOTeams.FirstOrDefaultAsync(t => t.CustomUrl == teamId || t.TeamId == id);
		}

		// Error responses with a message for the user carry an ApiProblemDetails, which the client translates by its code.

		protected BadRequestObjectResult BadRequest(ApiMessage error)
		{
			return new BadRequestObjectResult(new ApiProblemDetails(error, StatusCodes.Status400BadRequest));
		}

		protected NotFoundObjectResult NotFound(ApiMessage error)
		{
			return new NotFoundObjectResult(new ApiProblemDetails(error, StatusCodes.Status404NotFound));
		}

		protected ConflictObjectResult Conflict(ApiMessage error)
		{
			return new ConflictObjectResult(new ApiProblemDetails(error, StatusCodes.Status409Conflict));
		}

		protected UnauthorizedObjectResult Unauthorized(ApiMessage error)
		{
			return new UnauthorizedObjectResult(new ApiProblemDetails(error, StatusCodes.Status401Unauthorized));
		}

		protected ObjectResult StatusCode(int statusCode, ApiMessage error)
		{
			return new ObjectResult(new ApiProblemDetails(error, statusCode)) { StatusCode = statusCode };
		}

		/// <summary>A 400 with every error of a failed Identity operation, each translatable as an <c>identity.&lt;Code&gt;</c> message.</summary>
		protected BadRequestObjectResult IdentityProblem(IdentityResult result)
		{
			List<ApiMessage> errors = result.Errors.Select(ApiIdentityErrorDescriber.ToApiMessage).ToList();
			ApiMessage error = errors.Count == 1 ? errors[0] : ApiMessages.AccountNotSaved;
			return new BadRequestObjectResult(new ApiProblemDetails(error, StatusCodes.Status400BadRequest)
			{
				Errors = errors.Count > 1 ? errors : null
			});
		}
	}
}
