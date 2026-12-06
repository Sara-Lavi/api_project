using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using ApiProject.Entities;
using ApiProject.Services;
using Zxcvbn;

// For more information on enabling Web API for empty projects, visit https://go.microsoft.com/fwlink/?LinkID=397860

namespace ApiProject.Controllers
{

    [Route("api/[controller]")]
    [ApiController]
    public class UsersController : ControllerBase
    {
        private readonly IUserService _userService;
        private readonly IPasswordService _passwordService;

        public UsersController(IUserService userService, IPasswordService passwordService)
        {
            _userService = userService;
            _passwordService = passwordService;
        }

        // GET api/<UsersController>/5
        [HttpGet("{id}")]
        public async Task<ActionResult<User>> Get(int id)
        {
            User? user = await _userService.GetByIdAsync(id);

            if (user != null)
                return Ok(user);
            return NotFound();
        }

        // POST api/<UsersController>
        [HttpPost]
        public async Task<ActionResult<User>> Post([FromBody]User user)
        {
            if (_passwordService.CheckStrongPass(user.Password) < 3)
                return BadRequest("Password too weak");

            User user_1 = await _userService.NewUserAsync(user);
            return CreatedAtAction(nameof(Get), new { id = user_1.Id }, user_1);
        }  

        [HttpPost("login")]
        public async Task<ActionResult<User>> Post([FromBody] LoginUser userlogin)
        { 
            User user = await _userService.LoginAsync(userlogin);
            if(user != null)
                return Ok(user);
            return NoContent();
        }

        // PUT api/<UsersController>/5
        [HttpPut("{id}")]
        public async Task<IActionResult> Put(int id, [FromBody]User user)
        {
            if (_passwordService.CheckStrongPass(user.Password) < 3)
                return BadRequest("Password too weak");

            await _userService.UpdateAsync(id, user);
            return Ok();
        }
    }
}
