using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using WebAPI.DTO;
using WebAPI.Infrastructure;
using WebAPI.Models;

namespace WebAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        public readonly DataAccess dataAccess;
        public readonly TokenProvider tokenProvider;

        public AuthController(DataAccess dataAccess, TokenProvider tokenProvider)
        {
            this.dataAccess = dataAccess;
            this.tokenProvider = tokenProvider;
        }

        [HttpPost("register")]
        public async Task<ActionResult> Register(RegisterRequest request)
        {
            string hashedPassword = BCrypt.Net.BCrypt.HashPassword(request.Password);
            var result = dataAccess.RegisterUser(request.Email, hashedPassword, request.Role);
            if (result)
            {
                return Ok();
            } 
            else
            {
                return Conflict(new { message = "Username already exists!" });
            }
        }

        [HttpPost]
        public ActionResult<AuthResponse> Login(AuthRequest request)
        {
            AuthResponse response = new AuthResponse();

            var attempt = dataAccess.GetLoginAttempt(request.Email);
            if (attempt != null && attempt.LockedUntil != null && attempt.LockedUntil > DateTime.UtcNow)
            {
                return StatusCode(423, new
                {
                    message = "Account locked.",
                    lockedUntil = attempt.LockedUntil
                });
            }

            var user = dataAccess.FindUserByEmail(request.Email);
            if (user == null)
                return BadRequest("User is not found!");

            var verifyPassword = BCrypt.Net.BCrypt.Verify(request.Password, user.Password);
            if (!verifyPassword)
            {
                if (attempt == null)
                {
                    dataAccess.InsertLoginAttempt(new LoginAttempt
                    {
                        Email = request.Email,
                        Count = 1,
                        LockedUntil = null
                    });
                }
                else
                {
                    attempt.Count++;
                    if (attempt.Count >= 3)
                        attempt.LockedUntil = DateTime.UtcNow.AddMinutes(5);

                    dataAccess.UpdateLoginAttempt(attempt);
                }

                if (attempt != null && attempt.LockedUntil != null)
                {
                    return StatusCode(423, new
                    {
                        message = "Account locked.",
                        lockedUntil = attempt.LockedUntil
                    });
                }

                return BadRequest("Wrong Password!");
            }

            if (attempt != null)
                dataAccess.DeleteLoginAttempt(request.Email);

            var token = tokenProvider.GenerateToken(user);
            response.AccessToken = token.AccessToken;
            response.RefreshToken = token.RefreshToken.Token;

            dataAccess.DisableUserTokenByEmail(request.Email);
            dataAccess.InsertRefreshToken(token.RefreshToken, request.Email);

            return Ok(response);
        }

        [HttpPost("refresh")]
        public ActionResult<AuthResponse> RefreshToken()
        {
            AuthResponse response = new AuthResponse();

            var refreshToken = Request.Cookies["refreshToken"];
            if (string.IsNullOrEmpty(refreshToken))
                return BadRequest();

            var isValid = dataAccess.IsRefreshTokenValid(refreshToken);
            if (!isValid)
                return BadRequest();

            var currentUser = dataAccess.FindUserByToken(refreshToken);
            if (currentUser == null)
                return BadRequest();

            var token = tokenProvider.GenerateToken(currentUser);
            response.AccessToken = token.AccessToken;
            response.RefreshToken = token.RefreshToken.Token;

            dataAccess.DisableUserToken(refreshToken);
            dataAccess.InsertRefreshToken(token.RefreshToken, currentUser.Email);
            return Ok(response);
        }

        [HttpPost("logout")]
        public ActionResult Logout()
        {
            var refreshToken = Request.Cookies["refreshtoken"];
            if (refreshToken != null)
                dataAccess.DisableUserToken(refreshToken);

            return Ok();
        }

    }
}
