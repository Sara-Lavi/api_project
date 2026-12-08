using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ApiProject.DTOs
{
    public record UserDto(int Id, string Email, string FirstName, string LastName);
    public record UserRequestDto([Required][EmailAddress] string Email, [Required] string FirstName, [Required] string LastName, [Required] string Password);
    public record LoginDto([Required][EmailAddress] string Email, [Required] string Password);
}
