using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;
using ApiProject.Repositories;
using ApiProject.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace ApiProject.Tests.UnitTests.Services
{
    public class UserServiceTests
    {
        private readonly Mock<IUserRepository> _userRepositoryMock;
        private readonly UserService _userService;

        public UserServiceTests()
        {
            _userRepositoryMock = new Mock<IUserRepository>();
            _userService = new UserService(_userRepositoryMock.Object, NullLogger<UserService>.Instance);
        }

        private static User CreateUser()
        {
            return new User { Id = 1, Email = "sara@example.com", FirstName = "Sara", LastName = "Levi", Password = "Str0ng!Pass" };
        }

        [Fact]
        public async Task NewUserAsync_ValidUser_ReturnsCreatedUser()
        {
            User newUser = CreateUser();
            _userRepositoryMock.Setup(repository => repository.CreateAsync(newUser)).ReturnsAsync(newUser);

            User createdUser = await _userService.NewUserAsync(newUser);

            Assert.Same(newUser, createdUser);
        }

        [Fact]
        public async Task LoginAsync_CorrectPassword_ReturnsUser()
        {
            User existingUser = CreateUser();
            _userRepositoryMock.Setup(repository => repository.LoginAsync("sara@example.com")).ReturnsAsync(existingUser);

            User? user = await _userService.LoginAsync("sara@example.com", "Str0ng!Pass");

            Assert.Same(existingUser, user);
        }

        [Fact]
        public async Task LoginAsync_WrongPassword_ReturnsNull()
        {
            _userRepositoryMock.Setup(repository => repository.LoginAsync("sara@example.com")).ReturnsAsync(CreateUser());

            User? user = await _userService.LoginAsync("sara@example.com", "WrongPassword");

            Assert.Null(user);
        }

        [Fact]
        public async Task LoginAsync_UnknownEmail_ReturnsNull()
        {
            _userRepositoryMock.Setup(repository => repository.LoginAsync(It.IsAny<string>())).ReturnsAsync((User?)null);

            User? user = await _userService.LoginAsync("unknown@example.com", "Str0ng!Pass");

            Assert.Null(user);
        }

        [Fact]
        public async Task UpdateAsync_ValidUser_CallsRepositoryWithIdAndUser()
        {
            User userToUpdate = CreateUser();

            await _userService.UpdateAsync(1, userToUpdate);

            _userRepositoryMock.Verify(repository => repository.UpdateAsync(1, userToUpdate), Times.Once);
        }

        [Fact]
        public async Task GetByIdAsync_ExistingId_ReturnsUser()
        {
            User existingUser = CreateUser();
            _userRepositoryMock.Setup(repository => repository.GetByIdAsync(1)).ReturnsAsync(existingUser);

            User? user = await _userService.GetByIdAsync(1);

            Assert.Same(existingUser, user);
        }

        [Fact]
        public async Task GetByIdAsync_UnknownId_ReturnsNull()
        {
            _userRepositoryMock.Setup(repository => repository.GetByIdAsync(It.IsAny<int>())).ReturnsAsync((User?)null);

            User? user = await _userService.GetByIdAsync(99);

            Assert.Null(user);
        }
    }
}
