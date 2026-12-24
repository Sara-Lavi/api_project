using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Services;

namespace ApiProject.Tests.UnitTests.Services
{
    public class PasswordServiceTests
    {
        private readonly PasswordService _passwordService = new PasswordService();

        [Fact]
        public void CheckStrongPass_StrongPassword_ReturnsHighScore()
        {
            int score = _passwordService.CheckStrongPass("Xk9#mPq2$vLw8!Rt");

            Assert.True(score >= 3, $"Expected a score of at least 3, got {score}");
        }

        [Theory]
        [InlineData("123456")]
        [InlineData("password")]
        public void CheckStrongPass_WeakPassword_ReturnsLowScore(string weakPassword)
        {
            int score = _passwordService.CheckStrongPass(weakPassword);

            Assert.True(score < 3, $"Expected a score below 3, got {score}");
        }

        [Fact]
        public void CheckStrongPass_EmptyPassword_ReturnsZero()
        {
            int score = _passwordService.CheckStrongPass("");

            Assert.Equal(0, score);
        }
    }
}
