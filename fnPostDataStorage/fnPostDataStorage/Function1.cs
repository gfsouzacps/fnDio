using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace fnPostDataStorage;

public class Function1
{
    private readonly ILogger<Function1> _logger;

    public Function1(ILogger<Function1> logger)
    {
        _logger = logger;
    }

    [Function("dataStorage")]
    public async Task<IActionResult> Run([HttpTrigger(AuthorizationLevel.Function, "post")] HttpRequest req)
    {
        _logger.LogInformation("Processando a imagem no Storage");

        if (!req.Headers.TryGetValue("file-type", out var fileTypeHeader))
        {
            return new BadRequestObjectResult("O cabeçalho 'file-type' é obrigatório.");
        }

        var fileType = fileTypeHeader.ToString();
        
        Stream fileStream;
        string fileName;
        string contentType;
        bool shouldDisposeStream = false;

        if (req.HasFormContentType)
        {
            var form = await req.ReadFormAsync();
            var file = form.Files["file"];

            if (file == null || file.Length == 0)
            {
                return new BadRequestObjectResult("O arquivo é obrigatório.");
            }
            
            fileStream = file.OpenReadStream();
            fileName = file.FileName;
            contentType = file.ContentType;
            shouldDisposeStream = true;
        }
        else
        {
            // Raw binary upload
            fileStream = req.Body;
            contentType = req.ContentType ?? "application/octet-stream";
            
            if (req.Headers.TryGetValue("file-name", out var fileNameHeader))
            {
                fileName = fileNameHeader.ToString();
            }
            else
            {
                fileName = $"{Guid.NewGuid()}.{fileType}";
            }
        }

        string connectionString = Environment.GetEnvironmentVariable("AzureWebJobsStorage");
        string containerName = fileType;
        BlobContainerClient containerClient = new BlobContainerClient(connectionString, containerName);

        await containerClient.CreateIfNotExistsAsync();
        await containerClient.SetAccessPolicyAsync(PublicAccessType.BlobContainer);

        var blob = containerClient.GetBlobClient(fileName);

        try
        {
            await blob.UploadAsync(fileStream, new BlobHttpHeaders { ContentType = contentType });
        }
        finally
        {
            if (shouldDisposeStream && fileStream != null)
            {
                fileStream.Dispose();
            }
        }

        _logger.LogInformation($"Arquivo {fileName} armazenado com sucesso");

        return new OkObjectResult(new
        {
            Message = "Arquivo armazenado com sucesso",
            FileName = fileName,
            BlobUri = blob.Uri.ToString()
        });
    }
}