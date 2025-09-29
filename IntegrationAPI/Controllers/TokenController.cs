using Microsoft.AspNetCore.Mvc;
using IntegrationAPI.Services;


[ApiController]
[Route("API/[controller]")]
public class TokenController : ControllerBase
{
    [HttpPost]
    public IActionResult GetToken([FromBody] TokenRequest request)
    {
        var validation = TokenRequestValidator.Validate(request);
        if (!validation.IsValid) return BadRequest(validation.Error);

        // TODO: generate token logic (JWT or later)
        return Ok(new { token = "dummy-token-for-now" });
    }
}

public class TokenRequest
{
    public string Username { get; set; }
    public string Password { get; set; }
}
