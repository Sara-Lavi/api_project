using Microsoft.AspNetCore.Mvc;
using Zxcvbn;
using ApiProject.Services;

// For more information on enabling Web API for empty projects, visit https://go.microsoft.com/fwlink/?LinkID=397860

namespace ApiProject.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class PasswordsController : ControllerBase
    {
        private readonly IPasswordService _passwordService;

        public PasswordsController(IPasswordService passwordService)
        {
            _passwordService = passwordService;
        }

        // POST api/<PasswordsController>
        [HttpPost]
        public IActionResult Post([FromBody] string pass)
        { 
            return Ok(_passwordService.CheckStrongPass(pass));
        }
    }
}
