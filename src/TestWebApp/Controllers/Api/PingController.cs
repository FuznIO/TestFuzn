using Microsoft.AspNetCore.Mvc;

namespace TestWebApp.Controllers.Api;

[ApiController]
[Route("api/[controller]")]
public class PingController : ControllerBase
{
    public PingController()
    {
    }

    [HttpGet]
    public ActionResult<string> Get()
    {
        return Ok("Pong");
    }

    [HttpGet("slow")]
    public async Task<ActionResult<string>> Slow([FromQuery] int delayMs = 200)
    {
        await Task.Delay(delayMs);
        return Ok("Pong");
    }

    [HttpGet("traceparent")]
    public ActionResult<string> Traceparent()
    {
        var header = Request.Headers["traceparent"].ToString();
        return Ok(header.Length == 0 ? "none" : header);
    }
}
