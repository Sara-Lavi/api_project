using ApiProject.DTOs;
using ApiProject.Entities;
using ApiProject.Services;
using AutoMapper;
using Microsoft.AspNetCore.Mvc;

// For more information on enabling Web API for empty projects, visit https://go.microsoft.com/fwlink/?LinkID=397860

namespace ApiProject.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class OrdersController : ControllerBase
    {
        private readonly IOrderService _orderService;
        private readonly IMapper _mapper;

        public OrdersController(IOrderService orderService, IMapper mapper)
        {
            _orderService = orderService;
            _mapper = mapper;
        }
        // GET api/<OrdersController>/5
        [HttpGet("{id}")]
        public async Task<ActionResult<DtoOrderPresentation>> Get(int id)
        {
            Order? order = await _orderService.GetByIdAsync(id);
            if (order == null)
            {
                return NotFound();
            }
            return Ok(_mapper.Map<DtoOrderPresentation>(order));
        }

        // POST api/<OrdersController>
        [HttpPost]
        public async Task<ActionResult<DtoOrderPresentation>> Post([FromBody] DtoOrderForCreate orderDto)
        {
            Order? newOrder = await _orderService.AddOrderAsync(_mapper.Map<Order>(orderDto));

            if (newOrder == null)
            {
                return BadRequest("the Order didn't created");
            }
            return CreatedAtAction(nameof(Get), new { id = newOrder.Id }, _mapper.Map<DtoOrderPresentation>(newOrder));
        }
    }
}
