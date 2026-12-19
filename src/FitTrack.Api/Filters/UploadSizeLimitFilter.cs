using System.Globalization;
using FitTrack.Api.Constants;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Options;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace FitTrack.Api.Filters;

// Applied to upload actions with [TypeFilter]. Runs before the form is read, so an oversize body is refused
// early: by the declared length, and by the server limit for a body that does not declare one.
public sealed class UploadSizeLimitFilter(IOptions<UploadOptions> options) : IAsyncResourceFilter
{
    public Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var limit = (long)options.Value.MaxSizeBytes + ImageConstants.MultipartOverheadBytes;
        var request = context.HttpContext.Request;

        if (request.ContentLength > limit)
        {
            var megabytes = (double)options.Value.MaxSizeBytes / ImageConstants.BytesPerMegabyte;
            throw new BusinessException(string.Format(
                CultureInfo.InvariantCulture,
                ImageMessages.TooLargeFormat,
                megabytes.ToString("0.##", CultureInfo.InvariantCulture)));
        }

        var feature = context.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false })
        {
            feature.MaxRequestBodySize = limit;
        }

        return next();
    }
}
