using Microsoft.IdentityModel.Tokens;
using System.Text;
using WebAPI.Models;
using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace WebAPI.Infrastructure
{
    public class TokenProvider
    {
        private readonly IConfiguration configuration;

        public TokenProvider(IConfiguration configuration)
        {
            this.configuration = configuration;
        }

        public Token GenerateToken(UserAccount userAccount)
        {
            var accessToken = GenerateAccessToken(userAccount);
            var refreshToken = GenerateRefreshToken();
            return new Token { 
                AccessToken = accessToken,
                RefreshToken = refreshToken
            };
        }

        private RefreshToken GenerateRefreshToken()
        {
            var refreshToken = new RefreshToken
            {
                Token = Guid.NewGuid().ToString(),
                Expires = DateTime.Now.AddMonths(1),
                CreatedDate = DateTime.Now,
                Enabled = true
            };

            return refreshToken;
        }

        private string GenerateAccessToken(UserAccount userAccount) 
        {
            string secretKey = configuration["JWT:SecretKey"];
            var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey));
            var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

            var tokenDescriptor = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity([
                    new Claim(ClaimTypes.Email, userAccount.Email),
                    new Claim(ClaimTypes.Role, userAccount.Role),
                    ]),
                Expires = DateTime.Now.AddSeconds(15),
                SigningCredentials = credentials,
                Issuer = configuration["JWT:Issuer"],
                Audience = configuration["JWT:Audience"]
            };

            return new JsonWebTokenHandler().CreateToken(tokenDescriptor);
        }
    }

    public class Token
    {
        public string AccessToken { get; set; }
        public RefreshToken RefreshToken { get; set; }
    }
}
