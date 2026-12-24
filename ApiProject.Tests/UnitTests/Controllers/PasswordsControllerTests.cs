using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Controllers;
using ApiProject.Services;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace ApiProject.Tests.UnitTests.Controllers
{
    public class PasswordsControllerTests
    {
        private readonly Mock<IPasswordService> _passwordServiceMock;
        private readonly PasswordsController _passwordsController;

        public PasswordsControllerTests()
        {
            _passwordServiceMock = new Mock<IPasswordService>();
            _passwordsController = new PasswordsController(_passwordServiceMock.Object);
        }

        [Fact]
        public void Post_StrongPassword_ReturnsOkWithHighScore()
        {
            _passwordServiceMock.Setup(service => service.CheckStrongPass("Xk9#mPq2$vLw8!Rt")).Returns(4);

            IActionResult result = _passwordsController.Post("Xk9#mPq2$vLw8!Rt");

            OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
            Assert.Equal(4, okResult.Value);
        }

        [Fact]
        public void Post_WeakPassword_ReturnsOkWithLowScore()
        {
            _passwordServiceMock.Setup(service => service.CheckStrongPass("123456")).Returns(0);

            IActionResult result = _passwordsController.Post("123456");

            OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
            Assert.Equal(0, okResult.Value);
        }
    }
}
