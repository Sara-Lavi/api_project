using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;
using ApiProject.Repositories;
using Microsoft.EntityFrameworkCore;

namespace ApiProject.Tests.IntegrationTests
{
    [Collection(DatabaseCollection.Name)]
    public class UserRepositoryIntegrationTests
    {
        private readonly DatabaseFixture _fixture;

        public UserRepositoryIntegrationTests(DatabaseFixture fixture)
        {
            _fixture = fixture;
        }

        // Each test uses its own email so tests stay independent of each other in the shared database.
        private static User CreateUser(string password = "Str0ng!Pass")
        {
            return new User { Email = $"{Guid.NewGuid():N}@example.com", FirstName = "Sara", LastName = "Levi", Password = password };
        }

        private async Task<User> SeedUserAsync()
        {
            using NespressoContext context = _fixture.CreateContext();
            User user = CreateUser();
            context.Users.Add(user);
            await context.SaveChangesAsync();
            return user;
        }

        [Fact]
        public async Task CreateAsync_ValidUser_SavesUserToDatabase()
        {
            using NespressoContext context = _fixture.CreateContext();
            UserRepository userRepository = new UserRepository(context);
            User newUser = CreateUser();

            User createdUser = await userRepository.CreateAsync(newUser);

            using NespressoContext verifyContext = _fixture.CreateContext();
            User? savedUser = await verifyContext.Users.FindAsync(createdUser.Id);
            Assert.NotNull(savedUser);
            Assert.Equal(newUser.Email, savedUser.Email);
        }

        [Fact]
        public async Task CreateAsync_PasswordLongerThanColumn_ThrowsDbUpdateException()
        {
            using NespressoContext context = _fixture.CreateContext();
            UserRepository userRepository = new UserRepository(context);
            User invalidUser = CreateUser(password: new string('a', 31));

            await Assert.ThrowsAsync<DbUpdateException>(() => userRepository.CreateAsync(invalidUser));
        }

        [Fact]
        public async Task LoginAsync_ExistingEmail_ReturnsUser()
        {
            User seededUser = await SeedUserAsync();
            using NespressoContext context = _fixture.CreateContext();
            UserRepository userRepository = new UserRepository(context);

            User? user = await userRepository.LoginAsync(seededUser.Email!);

            Assert.NotNull(user);
            Assert.Equal(seededUser.Id, user.Id);
        }

        [Fact]
        public async Task LoginAsync_UnknownEmail_ReturnsNull()
        {
            using NespressoContext context = _fixture.CreateContext();
            UserRepository userRepository = new UserRepository(context);

            User? user = await userRepository.LoginAsync("nobody@example.com");

            Assert.Null(user);
        }

        [Fact]
        public async Task UpdateAsync_ExistingUser_SavesNewValues()
        {
            User seededUser = await SeedUserAsync();
            using NespressoContext context = _fixture.CreateContext();
            UserRepository userRepository = new UserRepository(context);
            User updatedUser = new User { Email = seededUser.Email, FirstName = "Rivka", LastName = "Cohen", Password = "N3w!Password" };

            await userRepository.UpdateAsync(seededUser.Id, updatedUser);

            using NespressoContext verifyContext = _fixture.CreateContext();
            User? savedUser = await verifyContext.Users.FindAsync(seededUser.Id);
            Assert.NotNull(savedUser);
            Assert.Equal("Rivka", savedUser.FirstName);
            Assert.Equal("Cohen", savedUser.LastName);
        }

        [Fact]
        public async Task UpdateAsync_UnknownId_ThrowsDbUpdateConcurrencyException()
        {
            using NespressoContext context = _fixture.CreateContext();
            UserRepository userRepository = new UserRepository(context);

            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => userRepository.UpdateAsync(999999, CreateUser()));
        }

        [Fact]
        public async Task GetByIdAsync_ExistingId_ReturnsUser()
        {
            User seededUser = await SeedUserAsync();
            using NespressoContext context = _fixture.CreateContext();
            UserRepository userRepository = new UserRepository(context);

            User? user = await userRepository.GetByIdAsync(seededUser.Id);

            Assert.NotNull(user);
            Assert.Equal(seededUser.Email, user.Email);
        }

        [Fact]
        public async Task GetByIdAsync_UnknownId_ReturnsNull()
        {
            using NespressoContext context = _fixture.CreateContext();
            UserRepository userRepository = new UserRepository(context);

            User? user = await userRepository.GetByIdAsync(999999);

            Assert.Null(user);
        }
    }
}
