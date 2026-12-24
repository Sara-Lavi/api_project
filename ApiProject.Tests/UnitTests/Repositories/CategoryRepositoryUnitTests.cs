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
    public class CategoryRepositoryUnitTests
    {
        private readonly Mock<NespressoContext> _contextMock;
        private readonly CategoryRepository _categoryRepository;

        public CategoryRepositoryUnitTests()
        {
            _contextMock = new Mock<NespressoContext>(new DbContextOptions<NespressoContext>());
            _categoryRepository = new CategoryRepository(_contextMock.Object);
        }

        [Fact]
        public async Task GetAsync_CategoriesExist_ReturnsAllCategories()
        {
            List<Category> categories = new List<Category>
            {
                new Category { Id = 1, CategoryName = "Coffee" },
                new Category { Id = 2, CategoryName = "Machines" }
            };
            _contextMock.Setup(context => context.Categories).ReturnsDbSet(categories);

            IEnumerable<Category> result = await _categoryRepository.GetAsync();

            Assert.Equal(2, result.Count());
        }

        [Fact]
        public async Task GetAsync_NoCategories_ReturnsEmptyList()
        {
            _contextMock.Setup(context => context.Categories).ReturnsDbSet(new List<Category>());

            IEnumerable<Category> result = await _categoryRepository.GetAsync();

            Assert.Empty(result);
        }
    }
}
