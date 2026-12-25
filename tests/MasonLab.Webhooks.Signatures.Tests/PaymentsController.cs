using Microsoft.AspNetCore.Http;
using MasonLab.Webhooks.Signatures.AspNetCore;
using Microsoft.AspNetCore.Mvc;

namespace MasonLab.Webhooks.Signatures.Tests;

[ApiController]
[Route("mvc")]
public sealed class PaymentsController : ControllerBase
{
    [HttpPost("payments")]
    [WebhookSignature("stripe")]
    public IActionResult Post([FromBody] PaymentEvent payment) =>
        Ok($"{payment.Id}:{HttpContext.GetWebhookVerification()?.DeliveryId is not null}");
}
