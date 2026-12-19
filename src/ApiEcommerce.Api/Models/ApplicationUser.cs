using System;
using Microsoft.AspNetCore.Identity;

namespace ApiEcommerce.Api.Models;

public class ApplicationUser : IdentityUser
{
	public string? Name { get; set; }
}
