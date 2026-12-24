using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;
using ApiProject.Repositories;
using ApiProject.Services;
using Moq;

namespace ApiProject.Tests.UnitTests.Services
{
    public class CategoryServiceTests
    {
        private readonly Mock<ICategoryRepository> _categoryRepositoryMock;
        private readonly CategoryService _categoryService;

        public CategoryServiceTests()
        {
            _categoryRepositoryMock = new Mock<ICategoryRepository>();
            _categoryService = new CategoryService(_categoryRepositoryMock.Object);
        }

        [Fact]
        public async Task GetAsync_CategoriesExist_ReturnsCategoriesFromRepository()
        {
            List<Category> repositoryCategories = new List<Category> { new Category { Id = 1, CategoryName = "Coffee" } };
            _categoryRepositoryMock.Setup(repository => repository.GetAsync()).ReturnsAsync(repositoryCategories);

            IEnumerable<Category> categories = await _categoryService.GetAsync();

            Assert.Same(repositoryCategories, categories);
        }

        [Fact]
        public async Task GetAsync_NoCategories_ReturnsEmptyList()
        {
            _categoryRepositoryMock.Setup(repository => repository.GetAsync()).ReturnsAsync(new List<Category>());

            IEnumerable<Category> categories = await _categoryService.GetAsync();

            Assert.Empty(categories);
        }
    }
}
