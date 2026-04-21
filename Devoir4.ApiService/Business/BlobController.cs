using Azure.Storage.Blobs;
using MVC.Models;

namespace MVC.Business
{
    public class BlobController
    {
        private readonly IConfiguration _configuration;

        public BlobController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public async Task<string> PushImageToBlob(IFormFile formFile, Guid imageGuid)
        {
            var blobConnectionString = _configuration.GetConnectionString("unvalidated")
                ?? _configuration.GetConnectionString("blobs")
                ?? _configuration.GetConnectionString("storage");

            var containerName = _configuration["ApplicationConfiguration:UnvalidatedBlob"] ?? "unvalidated";

            using var ms = new MemoryStream();

            if (formFile.Length > 40971520)
                throw new ExceptionFilesize();

            await formFile.CopyToAsync(ms);

            var serviceClient = new BlobServiceClient(blobConnectionString);
            var blobClient = serviceClient.GetBlobContainerClient(containerName);

            await blobClient.CreateIfNotExistsAsync();

            ms.Position = 0;
            await blobClient.UploadBlobAsync(imageGuid.ToString(), ms);

            return blobClient.Uri.AbsoluteUri + "/" + imageGuid.ToString();
        }

        public async Task<Stream?> GetImageFromBlob(string imageId)
        {
            var blobConnectionString = _configuration.GetConnectionString("validated")
                ?? _configuration.GetConnectionString("unvalidated")
                ?? _configuration.GetConnectionString("blobs");

            var validatedContainer = _configuration["ApplicationConfiguration:ValidatedBlob"] ?? "validated";
            var unvalidatedContainer = _configuration["ApplicationConfiguration:UnvalidatedBlob"] ?? "unvalidated";

            var serviceClient = new BlobServiceClient(blobConnectionString);

            // Cherche d'abord dans validated, ensuite dans unvalidated
            foreach (var container in new[] { validatedContainer, unvalidatedContainer })
            {
                var containerClient = serviceClient.GetBlobContainerClient(container);
                var blobClient = containerClient.GetBlobClient(imageId);

                if (await blobClient.ExistsAsync())
                {
                    var ms = new MemoryStream();
                    await blobClient.DownloadToAsync(ms);
                    ms.Position = 0;
                    return ms;
                }
            }

            return null;
        }
    }

    public class ExceptionFilesize : Exception
    {
        public ExceptionFilesize() { }
    }
}