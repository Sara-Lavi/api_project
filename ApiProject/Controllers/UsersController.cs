using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using ApiProject.Entities;
using ApiProject.Services;
using ApiProject.DTOs;
using AutoMapper;

// For more information on enabling Web API for empty projects, visit https://go.microsoft.com/fwlink/?LinkID=397860

namespace ApiProject.Controllers
{

    [Route("api/[controller]")]
    [ApiController]
    public class UsersController : ControllerBase
    {
        private readonly IUserService _userService;
        private readonly IPasswordService _passwordService;
        private readonly IMapper _mapper;
        private readonly int _minScore;

        public UsersController(IUserService userService, IPasswordService passwordService, IMapper mapper, IConfiguration configuration)
        {
            _userService = userService;
            _passwordService = passwordService;
            _mapper = mapper;
            _minScore = configuration.GetValue<int>("PasswordStrength");
        }

        // GET api/<UsersController>/5
        [HttpGet("{id}")]
        public async Task<ActionResult<UserDto>> Get(int id)
        {
            User? user = await _userService.GetByIdAsync(id);

            if (user == null)
                return NotFound();
            return Ok(_mapper.Map<UserDto>(user));
        }

        // POST api/<UsersController>
        [HttpPost]
        public async Task<ActionResult<UserDto>> Post([FromBody] UserRequestDto userDto)
        {
            if (_passwordService.CheckStrongPass(userDto.Password) < _minScore)
                return BadRequest("Password too weak");

            User user_1 = await _userService.NewUserAsync(_mapper.Map<User>(userDto));
            return CreatedAtAction(nameof(Get), new { id = user_1.Id }, _mapper.Map<UserDto>(user_1));
        }  

        [HttpPost("login")]
        public async Task<ActionResult<UserDto>> Post([FromBody] LoginDto loginDto)
        {
            User? user = await _userService.LoginAsync(loginDto.Email, loginDto.Password);
            if (user == null)
                return NoContent();
            return Ok(_mapper.Map<UserDto>(user));
        }

        // PUT api/<UsersController>/5
        [HttpPut("{id}")]
        public async Task<IActionResult> Put(int id, [FromBody] UserRequestDto userDto)
        {
            if (_passwordService.CheckStrongPass(userDto.Password) < _minScore)
                return BadRequest("Password too weak");

            await _userService.UpdateAsync(id, _mapper.Map<User>(userDto));
            return Ok();
        }
    }
}
