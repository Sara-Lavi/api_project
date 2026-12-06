using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using ApiProject.Entities;
using Microsoft.EntityFrameworkCore;

namespace ApiProject.Repositories
{
    public class UserRepository : IUserRepository
    {
        private readonly NesspresoContext _context;

        public UserRepository(NesspresoContext context)
        {
            _context = context;
        }

        public async Task<User> CreateAsync(User user)
        {
            await _context.Users.AddAsync(user);
            await _context.SaveChangesAsync();

            return user;
        }

        public async Task<User?> LoginAsync(LoginUser userlogin)
        {
            return await _context.Users.FirstOrDefaultAsync(user => user.Email == userlogin.Email && user.Password == userlogin.Pass);
        }

        public async Task UpdateAsync(int id, User userToUpdate)
        {
            userToUpdate.Id = id;
            _context.Users.Update(userToUpdate);
            await _context.SaveChangesAsync();
        }

        public async Task<User?> GetByIdAsync(int id)
        {
            return await _context.Users.FindAsync(id);
        }
    }
}