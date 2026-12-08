using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;
using ApiProject.Repositories;

namespace ApiProject.Services
{
    public class UserService : IUserService
    {
        private readonly IUserRepository _userRepository;


        public UserService(IUserRepository userRepository)
        {
            _userRepository = userRepository;
        }

        public async Task<User> NewUserAsync(User user)
        {
            return await _userRepository.CreateAsync(user);
        }

        public async Task<User?> LoginAsync(string email, string password)
        {
            User user = await _userRepository.LoginAsync(email);
            if (user != null && user.Password == password)
            {
                return user;
            }
            return null;
        }

        public async Task UpdateAsync(int id, User users)
        {
            await _userRepository.UpdateAsync(id, users);
        }

        public async Task<User?> GetByIdAsync(int id)
        {
            return await _userRepository.GetByIdAsync(id);
        }
    }
}
