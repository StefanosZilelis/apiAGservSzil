using Microsoft.AspNetCore.Mvc;
using System.Net.Http;
using System.Threading.Tasks;
using apiAGservSzil.Services;

namespace apiAGservSzil.Controllers
{
    [ApiController]
    [Route("Dashboard")]
    //main controller
    public class DashboardController : ControllerBase
    {
        private readonly DashboardService _service;

        public DashboardController()
        {
            //HttpMessageHandler _handler = null;
            var _http = new HttpClient();
            _service = new DashboardService(_http);
        }

        [HttpGet]
        public async Task<IActionResult> Get(string city)
        {
            var result = await _service.BuildDashboard(city);
            return Ok(result);
        }
    }
}
