using Microsoft.AspNetCore.Mvc;

namespace GatewayMS.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class HealthController : ControllerBase
    {
        private readonly ILogger<HealthController> _logger;

        public HealthController(ILogger<HealthController> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Health check endpoint para verificar el estado del Gateway
        /// </summary>
        [HttpGet]
        [ProducesResponseType(200)]
        public IActionResult Get()
        {
            return Ok(new
            {
                status = "Healthy",
                service = "GatewayMS",
                timestamp = DateTime.UtcNow,
                version = "1.0.0"
            });
        }
    }
}