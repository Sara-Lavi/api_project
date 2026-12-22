using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;
using ApiProject.Repositories;
using Microsoft.Extensions.Logging;

namespace ApiProject.Services
{
    public class UserService : IUserService
    {
        private readonly IUserRepository _userRepository;
        private readonly ILogger<UserService> _logger;

        public UserService(IUserRepository userRepository, ILogger<UserService> logger)
        {
            _userRepository = userRepository;
            _logger = logger;
        }

        public async Task<User> NewUserAsync(User user)
        {
            _logger.LogInformation("New user registered. UserId: {UserId}", user.Id);
            return await _userRepository.CreateAsync(user);
        }

        public async Task<User?> LoginAsync(string email, string password)
        {
            User? user = await _userRepository.LoginAsync(email);
            if (user != null && user.Password == password)
            {
                _logger.LogInformation("User logged in. UserId: {UserId}", user.Id);
                return user;
            }
            return null;
        }

        public async Task UpdateAsync(int id, User user)
        {
            _logger.LogInformation("User updated items. UserId: {UserId}", id);
            await _userRepository.UpdateAsync(id, user);
        }

        public async Task<User?> GetByIdAsync(int id)
        {
            return await _userRepository.GetByIdAsync(id);
        }
    }
}
