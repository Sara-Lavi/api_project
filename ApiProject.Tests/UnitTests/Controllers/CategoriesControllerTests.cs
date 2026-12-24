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
using Moq;

namespace ApiProject.Tests.UnitTests.Controllers
{
    public class CategoriesControllerTests
    {
        private readonly Mock<ICategoryService> _categoryServiceMock;
        private readonly Mock<IMapper> _mapperMock;
        private readonly CategoriesController _categoriesController;

        public CategoriesControllerTests()
        {
            _categoryServiceMock = new Mock<ICategoryService>();
            _mapperMock = new Mock<IMapper>();
            _categoriesController = new CategoriesController(_categoryServiceMock.Object, _mapperMock.Object);
        }

        [Fact]
        public async Task Get_CategoriesFound_ReturnsOkWithCategoryDtos()
        {
            List<Category> categories = new List<Category> { new Category { Id = 1, CategoryName = "Coffee" } };
            List<CategoryDto> categoryDtos = new List<CategoryDto> { new CategoryDto(1, "Coffee") };
            _categoryServiceMock.Setup(service => service.GetAsync()).ReturnsAsync(categories);
            _mapperMock.Setup(mapper => mapper.Map<IEnumerable<CategoryDto>>(categories)).Returns(categoryDtos);

            ActionResult<IEnumerable<CategoryDto>> result = await _categoriesController.Get();

            OkObjectResult okResult = Assert.IsType<OkObjectResult>(result.Result);
            Assert.Same(categoryDtos, okResult.Value);
        }

        [Fact]
        public async Task Get_ServiceReturnsNull_ReturnsNotFound()
        {
            _categoryServiceMock.Setup(service => service.GetAsync()).ReturnsAsync((IEnumerable<Category>)null!);

            ActionResult<IEnumerable<CategoryDto>> result = await _categoriesController.Get();

            Assert.IsType<NotFoundResult>(result.Result);
        }
    }
}
