using Microsoft.AspNetCore.Mvc;

namespace GatewayMS.Controllers
{
    public class RegisterRequest
    {
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Dni { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string? Role { get; set; }
        public string? ImageUrl { get; set; }
    }

    public class UserResponse
    {
        public int UserId { get; set; }
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Dni { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
        public string Role { get; set; } = string.Empty;
    }

    [ApiController]
    [Route("api/[controller]")]
    public class RegisterController : ControllerBase
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<RegisterController> _logger;

        public RegisterController(
            IHttpClientFactory httpClientFactory,
            ILogger<RegisterController> logger)
        {
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        /// <summary>
        /// Endpoint de registro orquestado - Crea usuario en AuthMS y paciente/doctor en DirectoryMS
        /// </summary>
        [HttpPost]
        [ProducesResponseType(typeof(UserResponse), 200)]
        [ProducesResponseType(400)]
        [ProducesResponseType(500)]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        {
            _logger.LogInformation("Iniciando registro de usuario: {Email}, Rol: {Role}",
                request.Email, request.Role ?? "Patient");

            try
            {
                // Paso 1: Registrar usuario en AuthMS
                var authClient = _httpClientFactory.CreateClient("AuthMS");

                var authResponse = await authClient.PostAsJsonAsync("/api/v1/User/register", request);

                if (!authResponse.IsSuccessStatusCode)
                {
                    var errorContent = await authResponse.Content.ReadAsStringAsync();
                    _logger.LogWarning("Error en AuthMS: {StatusCode} - {Error}",
                        authResponse.StatusCode, errorContent);

                    return StatusCode(
                        (int)authResponse.StatusCode,
                        new { message = "Error al registrar usuario", details = errorContent });
                }

                var userResponse = await authResponse.Content.ReadFromJsonAsync<UserResponse>();

                if (userResponse == null)
                {
                    return StatusCode(500, new { message = "Error al procesar respuesta de AuthMS" });
                }

                _logger.LogInformation("Usuario creado en AuthMS exitosamente. UserId: {UserId}",
                    userResponse.UserId);

                // Paso 2: Crear en DirectoryMS según el rol
                var directoryCreated = false;

                try
                {
                    var directoryClient = _httpClientFactory.CreateClient("DirectoryMS");

                    if (userResponse.Role == "Patient")
                    {
                        _logger.LogInformation("Creando paciente en DirectoryMS para UserId: {UserId}",
                            userResponse.UserId);

                        var patientRequest = new
                        {
                            userId = userResponse.UserId,
                            firstName = userResponse.FirstName,
                            lastName = userResponse.LastName,
                            dni = int.TryParse(userResponse.Dni, out var dniValue) ? dniValue : 0,
                            address = string.Empty,
                            dateOfBirth = DateOnly.FromDateTime(DateTime.Today.AddYears(-25)),
                            healthPlan = "Pendiente",
                            membershipNumber = $"TEMP-{userResponse.UserId}"
                        };

                        var directoryResponse = await directoryClient.PostAsJsonAsync(
                            "/api/v1/Patient",
                            patientRequest);

                        directoryCreated = directoryResponse.IsSuccessStatusCode;

                        if (directoryCreated)
                        {
                            _logger.LogInformation("Paciente creado exitosamente en DirectoryMS para UserId: {UserId}",
                                userResponse.UserId);
                        }
                        else
                        {
                            var errorContent = await directoryResponse.Content.ReadAsStringAsync();
                            _logger.LogWarning("Error al crear paciente en DirectoryMS: {StatusCode} - {Error}",
                                directoryResponse.StatusCode, errorContent);
                        }
                    }
                    else if (userResponse.Role == "Doctor")
                    {
                        _logger.LogInformation("Creando doctor en DirectoryMS para UserId: {UserId}",
                            userResponse.UserId);

                        var doctorRequest = new
                        {
                            userId = userResponse.UserId,
                            firstName = userResponse.FirstName,
                            lastName = userResponse.LastName,
                            licenseNumber = "PENDING",
                            biography = (string?)null
                        };

                        var directoryResponse = await directoryClient.PostAsJsonAsync(
                            "/api/v1/Doctor",
                            doctorRequest);

                        directoryCreated = directoryResponse.IsSuccessStatusCode;

                        if (directoryCreated)
                        {
                            _logger.LogInformation("Doctor creado exitosamente en DirectoryMS para UserId: {UserId}",
                                userResponse.UserId);
                        }
                        else
                        {
                            var errorContent = await directoryResponse.Content.ReadAsStringAsync();
                            _logger.LogWarning("Error al crear doctor en DirectoryMS: {StatusCode} - {Error}",
                                directoryResponse.StatusCode, errorContent);
                        }
                    }
                }
                catch (HttpRequestException ex)
                {
                    _logger.LogError(ex, "Error de conexión al intentar crear en DirectoryMS para UserId: {UserId}",
                        userResponse.UserId);
                }
                catch (TaskCanceledException ex)
                {
                    _logger.LogError(ex, "Timeout al intentar crear en DirectoryMS para UserId: {UserId}",
                        userResponse.UserId);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error inesperado al crear en DirectoryMS para UserId: {UserId}",
                        userResponse.UserId);
                }

                // IMPORTANTE: Aunque DirectoryMS falle, el usuario ya está creado en AuthMS
                // Retornamos éxito pero logueamos si hubo problema en Directory
                if (!directoryCreated && !string.IsNullOrEmpty(userResponse.Role))
                {
                    _logger.LogWarning(
                        "Usuario registrado exitosamente en AuthMS pero no se pudo crear en DirectoryMS. UserId: {UserId}, Role: {Role}",
                        userResponse.UserId, userResponse.Role);
                }

                return Ok(new
                {
                    success = true,
                    message = "Usuario registrado exitosamente",
                    data = userResponse,
                    directoryCreated = directoryCreated
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado durante el registro");
                return StatusCode(500, new { message = "Error interno del servidor", error = ex.Message });
            }
        }
    }
}