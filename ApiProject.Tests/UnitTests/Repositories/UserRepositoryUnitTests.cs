using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;
using ApiProject.Repositories;
using Microsoft.EntityFrameworkCore;
using Moq;
using Moq.EntityFrameworkCore;

namespace ApiProject.Tests.UnitTests.Repositories
{
    public class UserRepositoryUnitTests
    {
        private readonly Mock<NespressoContext> _contextMock;
        private readonly UserRepository _userRepository;

        public UserRepositoryUnitTests()
        {
            _contextMock = new Mock<NespressoContext>(new DbContextOptions<NespressoContext>());
            _userRepository = new UserRepository(_contextMock.Object);
        }

        private static User CreateUser(int id = 1, string email = "sara@example.com")
        {
            return new User { Id = id, Email = email, FirstName = "Sara", LastName = "Levi", Password = "Str0ng!Pass" };
        }

        [Fact]
        public async Task LoginAsync_ExistingEmail_ReturnsMatchingUser()
        {
            User existingUser = CreateUser();
            _contextMock.Setup(context => context.Users).ReturnsDbSet(new List<User> { existingUser });

            User? user = await _userRepository.LoginAsync("sara@example.com");

            Assert.NotNull(user);
            Assert.Equal(existingUser.Id, user.Id);
        }

        [Fact]
        public async Task LoginAsync_UnknownEmail_ReturnsNull()
        {
            _contextMock.Setup(context => context.Users).ReturnsDbSet(new List<User> { CreateUser() });

            User? user = await _userRepository.LoginAsync("unknown@example.com");

            Assert.Null(user);
        }

        [Fact]
        public async Task CreateAsync_ValidUser_AddsUserAndSavesChanges()
        {
            Mock<DbSet<User>> usersMock = new Mock<DbSet<User>>();
            _contextMock.Setup(context => context.Users).Returns(usersMock.Object);
            User newUser = CreateUser();

            User createdUser = await _userRepository.CreateAsync(newUser);

            Assert.Same(newUser, createdUser);
            usersMock.Verify(users => users.AddAsync(newUser, It.IsAny<CancellationToken>()), Times.Once);
            _contextMock.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task UpdateAsync_ExistingUser_SetsIdFromRouteAndSavesChanges()
        {
            Mock<DbSet<User>> usersMock = new Mock<DbSet<User>>();
            _contextMock.Setup(context => context.Users).Returns(usersMock.Object);
            User userToUpdate = CreateUser(id: 0);

            await _userRepository.UpdateAsync(7, userToUpdate);

            Assert.Equal(7, userToUpdate.Id);
            usersMock.Verify(users => users.Update(userToUpdate), Times.Once);
            _contextMock.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        // EF throws DbUpdateConcurrencyException when the UPDATE affects no rows, i.e. the user does not exist.
        [Fact]
        public async Task UpdateAsync_UnknownId_ThrowsDbUpdateConcurrencyException()
        {
            Mock<DbSet<User>> usersMock = new Mock<DbSet<User>>();
            _contextMock.Setup(context => context.Users).Returns(usersMock.Object);
            _contextMock
                .Setup(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new DbUpdateConcurrencyException("The user does not exist."));

            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => _userRepository.UpdateAsync(99, CreateUser(id: 0)));
        }

        [Fact]
        public async Task GetByIdAsync_ExistingId_ReturnsUser()
        {
            User existingUser = CreateUser(id: 3);
            Mock<DbSet<User>> usersMock = new Mock<DbSet<User>>();
            usersMock.Setup(users => users.FindAsync(3)).ReturnsAsync(existingUser);
            _contextMock.Setup(context => context.Users).Returns(usersMock.Object);

            User? user = await _userRepository.GetByIdAsync(3);

            Assert.Same(existingUser, user);
        }

        [Fact]
        public async Task GetByIdAsync_UnknownId_ReturnsNull()
        {
            Mock<DbSet<User>> usersMock = new Mock<DbSet<User>>();
            usersMock.Setup(users => users.FindAsync(It.IsAny<object[]>())).ReturnsAsync((User?)null);
            _contextMock.Setup(context => context.Users).Returns(usersMock.Object);

            User? user = await _userRepository.GetByIdAsync(99);

            Assert.Null(user);
        }
    }
}
