using Dapper; 
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using System.Data; 
using SendGrid.Helpers.Mail; 
using SendGrid;
using Function;

namespace FunctionProject 
{
    public class SendStatusEmail
    {
        private readonly ILogger<SendStatusEmail> _logger;
        private readonly IDbConnection _db;

        public SendStatusEmail(ILogger<SendStatusEmail> logger, IDbConnection db)
        {
            _logger = logger;
            _db = db;
        }

        [Function("SendStatusEmail")]
        public async Task<IActionResult> Run([HttpTrigger(AuthorizationLevel.Function, "post", Route = "email/{userId}")] HttpRequest req, int userId)
        {
            try
            {
                string requestBody = await new StreamReader(req.Body).ReadToEndAsync();
                dynamic data = JsonConvert.DeserializeObject(requestBody);
                
                string? status = data?.Status;
                string? message = data?.Message;

                if (string.IsNullOrEmpty(message) || string.IsNullOrEmpty(status))
                {
                    return new BadRequestObjectResult("Campos 'message' e 'status' são obrigatórios.");
                }

                _logger.LogInformation($"userId: {userId}, Body: {requestBody}, DB: {_db.Database}");

                var user = await _db.QueryFirstOrDefaultAsync<User>(
                    "SELECT [Name], [Email] FROM [User] WHERE [Id] = @Id", new { Id = userId });

                if (user == null || string.IsNullOrEmpty(user.Email))
                {
                     _logger.LogWarning($"Usuário com Id {userId} não encontrado ou sem e-mail.");
                     return new NotFoundObjectResult($"Usuário com Id {userId} não encontrado ou e-mail ausente.");
                }

                string htmlContent = $@"
            <!DOCTYPE html>
            <html>
            <head>
              <meta charset='UTF-8'>
              <title>Status da Operação</title>
            </head>
            <body style='font-family: Arial, sans-serif; background-color: #f9f9f9; padding: 20px;'>
              <div style='max-width: 600px; margin: auto; background-color: #ffffff; border: 1px solid #ddd; padding: 20px;'>
                <h2 style='color: #333;'>Atualização de Status</h2>
                <p style='font-size: 16px; color: #555;'>Olá, {user.Name}!</p>
                <p style='font-size: 16px; color: #555;'>Sua operação está atualmente com o seguinte status:</p>
                <p style='font-size: 18px; font-weight: bold; color: {(status == "Sucesso" ? "#28a745" : "#0078D4")};'>
                  {status}
                </p>
                <p style='font-size: 14px; color: #999;'>Este é um e-mail automático. Não é necessário responder.</p>
              </div>
            </body>
            </html>";

                var apiKey = Environment.GetEnvironmentVariable("SendGridApiKey");
                var client = new SendGridClient(apiKey);
                
                var from = new EmailAddress("seuemail@gmail.com", "Sistema"); 
                var subject = "Status da sua operação";
                var to = new EmailAddress(user.Email);
                var plainTextContent = $"Olá! Sua operação está com status: {status}";
                var msg = MailHelper.CreateSingleEmail(from, to, subject, plainTextContent, htmlContent);

                var response = await client.SendEmailAsync(msg);
                
                _logger.LogInformation($"Resposta SendGrid para {user.Email}: {response.StatusCode}");

                return new OkObjectResult($"Email enviado com sucesso para o Email: {user.Email}, Nome: {user.Name}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Ocorreu uma exceção não tratada na função SendStatusEmail.");
                return new StatusCodeResult(StatusCodes.Status500InternalServerError);
            }
        }
    }
}