using System.Threading.Tasks;
using ApiProject.Entities;
using ApiProject.Services;
using Microsoft.AspNetCore.Mvc;

// For more information on enabling Web API for empty projects, visit https://go.microsoft.com/fwlink/?LinkID=397860

namespace ApiProject.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CategoriesController : ControllerBase
    {
        private readonly ICategoryServicecs _categoryService;

        public CategoriesController(ICategoryServicecs categoryService)
        {
            _categoryService = categoryService;
        }
        // GET: api/<CategoriesController>
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Category>>> Get()
        {
            IEnumerable<Category> categories = await _categoryService.GetAsync();
            if (categories != null)
            {
                return Ok(categories);
            }
            return NotFound();
        }
    }
}
