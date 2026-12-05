using CampusCare;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

public sealed class JwtTokenIssuer(SymmetricSecurityKey key) : ITokenIssuer
{
    public Session Issue(User user)
    {
        var claims = new[] { new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Name, user.Name),
            new Claim(ClaimTypes.Role, user.Role) };
        var token = new JwtSecurityToken("CampusCare", "CampusCare", claims, expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new(user.Id, user.Name, user.Role, new JwtSecurityTokenHandler().WriteToken(token));
    }
}
