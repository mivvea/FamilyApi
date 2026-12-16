using FamilyApi.DataModels;
using FamilyApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net.Mail;
using MongoDB.Driver;

namespace FamilyApi.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class UserController : ControllerBase
    {
        private readonly UserService _userService;
        private readonly JwtService _jwtService;

        private readonly GroupAccess _access;

        public UserController(UserService userService, JwtService jwtService, IMongoDatabase database)
        {
            _access = new GroupAccess(database);
            _userService = userService;
            _jwtService = jwtService;
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] UserRequest registerRequest)
        {
            var user = await _userService.CreateUserAsync(registerRequest.Name, registerRequest.Password);

            if (user == null)
                return BadRequest("User with this name already exists.");

            return Ok(new { Message = "User created successfully", UserId = user.Id });
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] UserRequest loginRequest)
        {
            var user = await _userService.ValidateUserCredentialsAsync(loginRequest.Name, loginRequest.Password);
            if (user == null)
                return Unauthorized("Invalid credentials");

            var token = _jwtService.GenerateJwtToken(user);
            return Ok(new { Token = token });
        }

        [Authorize]
        [HttpPut("edit")]
        public async Task<IActionResult> EditUser([FromBody] UserRequest editRequest)
        {
            var me = await _access.CurrentUserAsync(User);
            if (me == null)
                return Unauthorized();

            var invalid = Validate(editRequest);
            if (invalid != null)
                return BadRequest(invalid);

            var updatedUser = await _userService.UpdateUserAsync(me.Name, editRequest);
            if (updatedUser == null)
                return BadRequest("Failed to update user. Name might already exist.");

            return Ok(new { Message = "User updated successfully", UserId = updatedUser.Id });
        }

        // Private details that the shared user list leaves out
        [Authorize]
        [HttpGet("me")]
        public async Task<IActionResult> Me()
        {
            var me = await _access.CurrentUserAsync(User);
            if (me == null)
                return Unauthorized();

            return Ok(new { me.Name, me.Email, me.Birthday, me.StoryTheme });
        }

        private static readonly string[] StoryThemes = ["auto", "classic", "christmas", "birthday"];

        private static string? Validate(UserRequest request)
        {
            if (!string.IsNullOrWhiteSpace(request.StoryTheme) && !StoryThemes.Contains(request.StoryTheme.Trim()))
                return "Story style must be auto, classic, christmas or birthday.";

            if (!string.IsNullOrWhiteSpace(request.Email) && !MailAddress.TryCreate(request.Email.Trim(), out _))
                return "That email address doesn't look right.";

            if (!string.IsNullOrWhiteSpace(request.Birthday)
                && (!DateOnly.TryParseExact(request.Birthday.Trim(), "yyyy-MM-dd", out var birthday)
                    || birthday.Year < 1900 || birthday > DateOnly.FromDateTime(DateTime.UtcNow)))
                return "Birthday must be a past date like 1990-05-31.";

            return null;
        }

        // Only people who share a group with me
        [Authorize]
        [HttpGet("list")]
        public async Task<IActionResult> List()
        {
            var me = await _access.CurrentUserAsync(User);
            if (me?.Id == null)
                return Unauthorized();

            var ids = await _access.VisibleIdsAsync(me.Id);
            return Ok(_userService.GetUsersWithNameAndPhoto(ids));
        }
    }
}
