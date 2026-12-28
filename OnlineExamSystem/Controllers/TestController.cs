using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Distributed;
using System;
using System.Threading.Tasks;



namespace OnlineExamSystem.Controllers
{
    [AllowAnonymous]
    public class TestController : Controller
    {
        private readonly IDistributedCache _cache;
        public TestController(IDistributedCache cache) => _cache = cache;

        public async Task<IActionResult> Index()
        {
            var cached = await _cache.GetStringAsync("test-time");
            if (cached == null)
            {
                cached = DateTime.Now.ToString();
                await _cache.SetStringAsync("test-time", cached, new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
                });
                return Content("From SQL / Fresh: " + cached);
            }
            return Content("From Redis: " + cached);
        }
    }
}
