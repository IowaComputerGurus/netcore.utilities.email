using ICG.NetCore.Utilities.Email;

var builder = WebApplication.CreateBuilder(args);

// Same registration as Production. Outside Production, a missing Resend API key means every email is
// captured to .email-outbox/ instead of being sent, so this sample runs with no secrets at all.
builder.Services.UseIcgNetCoreUtilitiesEmailResend(builder.Configuration);

var app = builder.Build();

// Development-only inbox for captured email: /_dev/emails (HTML) and /_dev/emails/api/emails (JSON)
app.MapIcgEmailOutbox();

app.MapGet("/", () => Results.Redirect("/_dev/emails"));

app.MapPost("/signup", async (SignupRequest? request, IEmailService email) =>
{
    //Nullable so a missing body gets a helpful message instead of a bare 400 from model binding
    if (request == null || string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Name))
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["request"] = ["Send a JSON body with name and email, e.g. {\"name\":\"Ada\",\"email\":\"ada@example.com\"}."]
        });

    var body = $"<p>Hi {System.Net.WebUtility.HtmlEncode(request.Name)},</p>" +
               "<p>Thanks for signing up! Your account is ready.</p>";
    var sent = await email.SendMessageAsync(request.Email, "Welcome aboard", body);

    return sent ? Results.Accepted() : Results.Problem("The welcome email could not be sent.");
});

app.Run();

/// <summary>
///     A new account sign-up
/// </summary>
public record SignupRequest(string Name, string Email);

/// <summary>
///     Exposed for WebApplicationFactory in the tests
/// </summary>
public partial class Program;
