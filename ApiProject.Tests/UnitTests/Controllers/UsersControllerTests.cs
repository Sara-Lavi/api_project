using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Controllers;
using ApiProject.DTOs;
using ApiProject.Entities;
using ApiProject.Services;
using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Moq;

namespace ApiProject.Tests.UnitTests.Controllers
{
    public class UsersControllerTests
    {
        private const int MinPasswordScore = 3;

        private readonly Mock<IUserService> _userServiceMock;
        private readonly Mock<IPasswordService> _passwordServiceMock;
        private readonly Mock<IMapper> _mapperMock;
        private readonly UsersController _usersController;

        private readonly User _user = new User { Id = 1, Email = "sara@example.com", FirstName = "Sara", LastName = "Levi", Password = "Str0ng!Pass" };
        private readonly UserDto _userDto = new UserDto(1, "sara@example.com", "Sara", "Levi");
        private readonly UserRequestDto _userRequestDto = new UserRequestDto("sara@example.com", "Sara", "Levi", "Str0ng!Pass");

        public UsersControllerTests()
        {
            _userServiceMock = new Mock<IUserService>();
            _passwordServiceMock = new Mock<IPasswordService>();
            _mapperMock = new Mock<IMapper>();
            IConfiguration configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["PasswordStrength"] = MinPasswordScore.ToString() })
                .Build();
            _usersController = new UsersController(_userServiceMock.Object, _passwordServiceMock.Object, _mapperMock.Object, configuration);

            _mapperMock.Setup(mapper => mapper.Map<UserDto>(_user)).Returns(_userDto);
            _mapperMock.Setup(mapper => mapper.Map<User>(_userRequestDto)).Returns(_user);
        }

        [Fact]
        public async Task Get_ExistingId_ReturnsOkWithUserDto()
        {
            _userServiceMock.Setup(service => service.GetByIdAsync(1)).ReturnsAsync(_user);

            ActionResult<UserDto> result = await _usersController.Get(1);

            OkObjectResult okResult = Assert.IsType<OkObjectResult>(result.Result);
            Assert.Same(_userDto, okResult.Value);
        }

        [Fact]
        public async Task Get_UnknownId_ReturnsNotFound()
        {
            _userServiceMock.Setup(service => service.GetByIdAsync(It.IsAny<int>())).ReturnsAsync((User?)null);

            ActionResult<UserDto> result = await _usersController.Get(99);

            Assert.IsType<NotFoundResult>(result.Result);
        }

        [Fact]
        public async Task Post_StrongPassword_ReturnsCreatedAtGet()
        {
            _passwordServiceMock.Setup(service => service.CheckStrongPass(_userRequestDto.Password)).Returns(MinPasswordScore);
            _userServiceMock.Setup(service => service.NewUserAsync(_user)).ReturnsAsync(_user);

            ActionResult<UserDto> result = await _usersController.Post(_userRequestDto);

            CreatedAtActionResult createdResult = Assert.IsType<CreatedAtActionResult>(result.Result);
            Assert.Equal(nameof(UsersController.Get), createdResult.ActionName);
            Assert.Equal(_user.Id, createdResult.RouteValues?["id"]);
            Assert.Same(_userDto, createdResult.Value);
        }

        [Fact]
        public async Task Post_WeakPassword_ReturnsBadRequestAndDoesNotCreateUser()
        {
            _passwordServiceMock.Setup(service => service.CheckStrongPass(It.IsAny<string>())).Returns(MinPasswordScore - 1);

            ActionResult<UserDto> result = await _usersController.Post(_userRequestDto);

            Assert.IsType<BadRequestObjectResult>(result.Result);
            _userServiceMock.Verify(service => service.NewUserAsync(It.IsAny<User>()), Times.Never);
        }

        [Fact]
        public async Task Login_CorrectCredentials_ReturnsOkWithUserDto()
        {
            LoginDto loginDto = new LoginDto("sara@example.com", "Str0ng!Pass");
            _userServiceMock.Setup(service => service.LoginAsync(loginDto.Email, loginDto.Password)).ReturnsAsync(_user);

            ActionResult<UserDto> result = await _usersController.Post(loginDto);

            OkObjectResult okResult = Assert.IsType<OkObjectResult>(result.Result);
            Assert.Same(_userDto, okResult.Value);
        }

        [Fact]
        public async Task Login_WrongCredentials_ReturnsNotFound()
        {
            LoginDto loginDto = new LoginDto("sara@example.com", "WrongPassword");
            _userServiceMock.Setup(service => service.LoginAsync(It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync((User?)null);

            ActionResult<UserDto> result = await _usersController.Post(loginDto);

            Assert.IsType<NotFoundResult>(result.Result);
        }

        [Fact]
        public async Task Put_StrongPassword_ReturnsNoContentAndUpdatesUser()
        {
            _passwordServiceMock.Setup(service => service.CheckStrongPass(_userRequestDto.Password)).Returns(MinPasswordScore);

            IActionResult result = await _usersController.Put(1, _userRequestDto);

            Assert.IsType<NoContentResult>(result);
            _userServiceMock.Verify(service => service.UpdateAsync(1, _user), Times.Once);
        }

        [Fact]
        public async Task Put_WeakPassword_ReturnsBadRequestAndDoesNotUpdate()
        {
            _passwordServiceMock.Setup(service => service.CheckStrongPass(It.IsAny<string>())).Returns(MinPasswordScore - 1);

            IActionResult result = await _usersController.Put(1, _userRequestDto);

            Assert.IsType<BadRequestObjectResult>(result);
            _userServiceMock.Verify(service => service.UpdateAsync(It.IsAny<int>(), It.IsAny<User>()), Times.Never);
        }
    }
}
