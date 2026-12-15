// <copyright file="FilesController.cs" company="WavePoint Co. Ltd.">
// Licensed under the MIT license. See LICENSE file in the samples root for full license information.
// </copyright>

using System.ComponentModel.DataAnnotations;
using LeadCMS.Data;
using LeadCMS.DTOs;
using LeadCMS.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeadCMS.Controllers
{
    [Authorize(Roles = "Admin")]
    [Route("api/[controller]")]
    public class FilesController : ControllerBase
    {
        private readonly PgDbContext pgDbContext;

        public FilesController(PgDbContext pgDbContext)
        {
            this.pgDbContext = pgDbContext;
        }

        [HttpPost]
        [ProducesResponseType(typeof(FileDetailsDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult> Post([FromForm] FileCreateDto fileCreateDto)
        {
            fileCreateDto.ScopeUid = fileCreateDto.ScopeUid.TrimStart('/');
            var incomingFileName = fileCreateDto.File!.FileName.ToTranslit().Slugify()!;
            var incomingFileExtension = Path.GetExtension(fileCreateDto.File!.FileName);
            var incomingFileSize = fileCreateDto.File!.Length; // bytes
            var incomingFileMimeType = ContentTypeHelper.GetMimeTypeOrThrow(incomingFileName, ModelState);

            using var fileStream = fileCreateDto.File.OpenReadStream();
            var fileInBytes = new byte[incomingFileSize];
            fileStream.ReadExactly(fileInBytes);

            var scopeAndFileExists = await pgDbContext!.Files!.Where(e => e.ScopeUid == fileCreateDto.ScopeUid && e.Name == incomingFileName!).ToArrayAsync();
            if (scopeAndFileExists.Any())
            {
                var uploadedFile = scopeAndFileExists!.FirstOrDefault();
                uploadedFile!.Data = fileInBytes;
                uploadedFile!.Size = incomingFileSize;

                pgDbContext.Files!.Update(uploadedFile);
            }
            else
            {
                var uploadedFile = new Entities.File()
                {
                    Name = incomingFileName,
                    Size = incomingFileSize,
                    Data = fileInBytes,
                    MimeType = incomingFileMimeType!,
                    ScopeUid = fileCreateDto.ScopeUid.Trim(),
                    Extension = incomingFileExtension,
                };

                await pgDbContext.Files!.AddAsync(uploadedFile);
            }

            await pgDbContext.SaveChangesAsync();

            Log.Information("Request scheme {0}", HttpContext.Request.Scheme);
            Log.Information("Request host {0}", HttpContext.Request.Host.Value);

            var fileData = new FileDetailsDto()
            {
                Location = Path.Combine(HttpContext.Request.Path, fileCreateDto.ScopeUid, incomingFileName).Replace("\\", "/"),
            };
            return CreatedAtAction(nameof(Get), new { scopeUid = fileCreateDto.ScopeUid, fileName = incomingFileName }, fileData);
        }

        [HttpGet]
        [AllowAnonymous]
        [Route("{*pathToFile}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult> Get([Required] string pathToFile)
        {
            pathToFile = Uri.UnescapeDataString(pathToFile);

            var scope = Path.GetDirectoryName(pathToFile)!.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var fname = Path.GetFileName(pathToFile);

            var uploadedFileData = await pgDbContext!.Files!.FirstOrDefaultAsync(e => e.ScopeUid == scope && e.Name == fname);

            return uploadedFileData == null
                ? throw new EntityNotFoundException(nameof(Entities.File), $"{pathToFile}")
                : (ActionResult)File(uploadedFileData!.Data, uploadedFileData.MimeType, uploadedFileData.Name);
        }
    }
}