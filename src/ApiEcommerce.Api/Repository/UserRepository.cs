using System;
using ApiEcommerce.Api.Data;
using ApiEcommerce.Api.Models;
using ApiEcommerce.Api.Models.Dtos;
using ApiEcommerce.Api.Repository.IRepository;
using Microsoft.EntityFrameworkCore;
using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using AutoMapper;

namespace ApiEcommerce.Api.Repository;

public class UserRepository : IUserRepository
{
	public readonly ApplicationDbContext _db;
	private string? secretKey;

	private readonly UserManager<ApplicationUser> _userManager;
	private readonly RoleManager<IdentityRole> _roleManager;
	private readonly IMapper _mapper;

	public UserRepository(
		ApplicationDbContext db,
		IConfiguration configuration,
		UserManager<ApplicationUser> userManager,
		RoleManager<IdentityRole> roleManager,
		IMapper mapper
	)
	{
		_db = db;
		secretKey = configuration.GetValue<string>("ApiSettings:SecretKey");
		_userManager = userManager;
		_roleManager = roleManager;
		_mapper = mapper;
	}

	public ApplicationUser? GetUser(string id)
	{
		return _db.ApplicationUsers.FirstOrDefault(u => u.Id == id);
	}

	public ICollection<ApplicationUser> GetUsers()
	{
		return _db.ApplicationUsers.OrderBy(u => u.UserName).ToList();
	}

	public bool IsUniqueUser(string username)
	{
		var normalizedUsername = _userManager.NormalizeName(username.Trim());
		return !_db.ApplicationUsers.Any(u => u.NormalizedUserName == normalizedUsername);
	}

	public async Task<UserLoginResponseDto?> Login(UserLoginDto userLoginDto)
	{
		/*
			Check "Username" isn't empty.
			If it is, it returns null.
		*/
		if (string.IsNullOrEmpty(userLoginDto.Username))
		{
			return null;
		}

		/*
			Looks up the user in the DB with FirstOrDefaultAsync.
			The comparison ignores case and extra spaces (ToLower().Trim()).
			If not user matches, it returns null.
		*/
		var user = await _db.ApplicationUsers.FirstOrDefaultAsync<ApplicationUser>(u => u.UserName != null && u.UserName.ToLower().Trim() == userLoginDto.Username.ToLower().Trim());
		if (user == null)
		{
			return null;
		}

		if (userLoginDto.Password == null)
		{
			return null;
		}

		/*
			Check the password with BCrypt.Verify.
			The DB never stores the real password, only a hash of it.
			BCrypt hashes the password the user typed and checks whether it matches the stored one.
			it returns null.
		*/
		bool isValid = await _userManager.CheckPasswordAsync(user, userLoginDto.Password);
		if (!isValid)
		{
			return null;
		}

		/*
			JWT
			Builds a JWT (JSON Web Token), which is the user's "pass" for later requests:
			- Claims are the data stored inside the token: id, username, and role.
			- Expires is set 2 hours from now.
			- SigningCredentials signs the token with your SecretKey (from ApiSettings:SecretKey in config) using HMAC-SHA256.
			  If anyone changes the token, the signature no longer matches and the server rejects it.
		*/
		var handlerToken = new JwtSecurityTokenHandler();
		if (string.IsNullOrWhiteSpace(secretKey))
		{
			throw new InvalidOperationException("SecretKey won't configure");
		}

		var roles = await _userManager.GetRolesAsync(user);
		var key = Encoding.UTF8.GetBytes(secretKey);
		var tokenDescriptor = new SecurityTokenDescriptor
		{
			Subject = new ClaimsIdentity(new[]
			{
				new Claim("id", user.Id.ToString()),
				new Claim("username", user.UserName ?? string.Empty),
				new Claim(ClaimTypes.Role, roles.FirstOrDefault() ?? string.Empty),
			}
			),
			Expires = DateTime.UtcNow.AddHours(2),
			SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
		};

		// Returns the token as a string, some user info and a success message.
		var token = handlerToken.CreateToken(tokenDescriptor);
		return new UserLoginResponseDto()
		{
			Token = handlerToken.WriteToken(token),
			User = _mapper.Map<UserDataDto>(user),
			Message = "User login correctly"
		};
	}

	public async Task<UserDataDto> Register(CreateUserDto createUserDto)
	{
		if (string.IsNullOrWhiteSpace(createUserDto.Username))
		{
			throw new ArgumentException("Username is required.", nameof(createUserDto));
		}

		if (string.IsNullOrEmpty(createUserDto.Password))
		{
			throw new ArgumentException("Password is required.", nameof(createUserDto));
		}

		var user = new ApplicationUser()
		{
			UserName = createUserDto.Username,
			Email = createUserDto.Username,
			Name = createUserDto.Name
		};

		var result = await _userManager.CreateAsync(user, createUserDto.Password);
		if (result.Succeeded)
		{
			// Public registration always gets the "User" role; admins are promoted separately.
			var userRole = "User";
			var roleExists = await _roleManager.RoleExistsAsync(userRole);
			if (!roleExists)
			{
				var identityRole = new IdentityRole(userRole);
				await _roleManager.CreateAsync(identityRole);
			}
			await _userManager.AddToRoleAsync(user, userRole);
			return _mapper.Map<UserDataDto>(user);
		}

		var errors = string.Join(", ", result.Errors.Select(e => e.Description));
		throw new ApplicationException($"We couldn't complete the registration: {errors}");
	}
}
