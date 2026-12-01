using System.Net;
using OneOf;
using OneOf.Types;
using RestSharp;
using SafetyCulture.Converters;
using SafetyCulture.Model;
using SafetyCulture.Model.Assets;
using SafetyCulture.Model.Audits;
using SafetyCulture.Model.DataFeeds;
using SafetyCulture.Model.Folders;
using SafetyCulture.Model.Groups;
using SafetyCulture.Model.Incidents;
using SafetyCulture.Model.Permissions;
using SafetyCulture.Model.ResponseSets;
using System.Text.Json;
using System.Text.Json.Serialization;
using SafetyCulture.Model.Templates;
using SafetyCulture.Model.Users;

namespace SafetyCulture.Client
{
    public class SafetyCultureClient
    {
        public RestClient Client { get; set; } = new(@"https://api.safetyculture.io/");

        /// <summary>
        /// Creates an audit
        /// </summary>
        /// <param name="bearerToken"></param>
        public SafetyCultureClient(string bearerToken)
        {
            var bearerToken1 = bearerToken;
            Client.AddDefaultHeader("Authorization", bearerToken1);
        }

        private static ResponseError EmptyBodyError(RestResponse response) =>
            new()
            {
                Message =
                    $"SafetyCulture API returned status {(int)response.StatusCode} ({response.StatusCode}) with an empty response body."
            };

        /// <summary>
        /// Updates the name of an existing SafetyCulture asset type.
        /// Endpoint: PATCH /assets/v1/types/{id}
        /// </summary>
        /// <param name="id">The global unique identifier of the type.</param>
        /// <param name="request">The asset type update request.</param>
        /// <returns>
        /// Updated asset type on success, otherwise a SafetyCulture error response.
        /// </returns>
        public async Task<OneOf<SafetyCultureAssetType, ResponseError>> UpdateAssetTypeAsync(
            string id,
            UpdateAssetTypeRequest request)
        {
            var restRequest = new RestRequest($"/assets/v1/types/{id}", Method.Patch);

            var jsonOptions = new JsonSerializerOptions
            {
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault
            };

            var jsonContent = JsonSerializer.Serialize(request, jsonOptions);
            restRequest.AddStringBody(jsonContent, DataFormat.Json);

            var response = await Client.ExecuteAsync(restRequest);

            if ((int)response.StatusCode >= 200 && (int)response.StatusCode <= 299)
            {
                var data = JsonSerializer.Deserialize<SafetyCultureAssetType>(response.Content!, jsonOptions);
                return data!;
            }

            var error = JsonSerializer.Deserialize<ResponseError>(response.Content!, jsonOptions);
            return error!;
        }

        /// <summary>
        /// Convenience overload for renaming an existing SafetyCulture asset type.
        /// SafetyCulture requires update_mask to specify which fields are being updated.
        /// </summary>
        /// <param name="id">The global unique identifier of the type.</param>
        /// <param name="name">The new name for the type.</param>
        /// <returns>
        /// Updated asset type on success, otherwise a SafetyCulture error response.
        /// </returns>
        public async Task<OneOf<SafetyCultureAssetType, ResponseError>> UpdateAssetTypeAsync(
            string id,
            string name)
        {
            var request = new UpdateAssetTypeRequest
            {
                Type = new SafetyCultureAssetType
                {
                    Name = name
                },
                UpdateMask = "name"
            };

            return await UpdateAssetTypeAsync(id, request);
        }


        public async Task<OneOf<SafetyCultureAssetTypeResponse, ResponseError>> CreateAssetTypeAsync(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return new ResponseError { Message = "Asset type name cannot be empty." };

            if (name.Length > 130)
                return new ResponseError
                    { Message = $"Asset type name exceeds 130 character limit: '{name}' ({name.Length} chars)." };

            var request = new RestRequest("/assets/v1/types", Method.Post);

            var jsonOptions = new JsonSerializerOptions
            {
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
                PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            };

            var jsonContent = JsonSerializer.Serialize(new { name }, jsonOptions);
            request.AddStringBody(jsonContent, DataFormat.Json);

            var response = await Client.ExecuteAsync(request);

            if (!response.IsSuccessful || string.IsNullOrWhiteSpace(response.Content))
            {
                var error = JsonSerializer.Deserialize<ResponseError>(response.Content ?? string.Empty, jsonOptions);
                return error!;
            }

            var data = JsonSerializer.Deserialize<SafetyCultureAssetTypeResponse>(response.Content, jsonOptions);
            return data!;
        }

        /// <summary>
        /// Gets an audit
        /// </summary>
        /// <param name="auditID">audit_xxxxxxxxxxxxxxxxxxxx</param>
        /// <returns></returns>
        public async Task<AuditLegacy> GetAuditLegacyAsync(string auditID)
        {
            var request = new RestRequest($"/audits/{auditID}");

            var response = await Client.ExecuteGetAsync<AuditLegacy>(request);

            return response.Data;
        }

        /// <summary>
        /// The web report link of an inspection. Never throws for an answer SafetyCulture gives: a refusal,
        /// a rate limit, a timeout or a body without a url all come back as a <see cref="ResponseError"/>
        /// naming the status, because the link is only a convenience in the emails and must never stop an
        /// inspection being processed.
        /// </summary>
        public async Task<OneOf<string, ResponseError>> GetInspectionWebReportLink(string auditID)
        {
            var request = new RestRequest($"/audits/{auditID}/web_report_link");
            var response = await Client.ExecuteGetAsync(request);

            if (!response.IsSuccessful)
            {
                var error = ReadError(response, "Reading the inspection's web report link failed");
                if (response.ErrorException is not null && string.IsNullOrWhiteSpace(response.Content))
                    error.Message += $" {response.ErrorException.GetType().Name}: {response.ErrorMessage}";
                return error;
            }

            if (string.IsNullOrWhiteSpace(response.Content))
                return EmptyBodyError(response);

            try
            {
                using var jsonDoc = JsonDocument.Parse(response.Content);
                if (jsonDoc.RootElement.ValueKind == JsonValueKind.Object &&
                    jsonDoc.RootElement.TryGetProperty("url", out var urlElement) &&
                    urlElement.ValueKind == JsonValueKind.String &&
                    urlElement.GetString() is { Length: > 0 } url)
                {
                    return url;
                }
            }
            catch (JsonException)
            {
                // Reported below with the body.
            }

            return new ResponseError
            {
                Code = (int)response.StatusCode,
                Message = $"SafetyCulture answered the web report link request without a url. Content: {response.Content}"
            };
        }

        /// <summary>
        /// Gets an audit
        /// </summary>
        /// <param name="inspectionID">audit_xxxxxxxxxxxxxxxxxxxx</param>
        /// <returns></returns>
        public async Task<InspectionResponse> GetInspectionAsync(string inspectionID)
        {
            var request = new RestRequest($"/inspections/v1/inspections/{inspectionID}");

            var response = await Client.ExecuteGetAsync<InspectionResponse>(request);

            return response.Data;
        }

        public async Task<List<InspectionAnswerResponse>> GetInspectionAnswersResponseAsync(string inspectionID)
        {
            var request = new RestRequest($"/inspections/v1/answers/{inspectionID}");
            var response = await Client.ExecuteGetAsync<List<InspectionAnswerResponse>>(request);
            var modified = $"[{response.Content.Replace("}\n{", "},\n{")}]";
            var result = JsonSerializer.Deserialize<List<InspectionAnswerResponse>>(modified);

            return result ?? [];
        }

        public async Task<OneOf<string, ResponseError>> CreateAssetAsync(Asset asset)
        {
            try
            {
                var request = new RestRequest("/assets/v1/assets", Method.Post);

                var jsonOptions = new JsonSerializerOptions
                {
                    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
                    PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
                    PropertyNameCaseInsensitive = true
                };

                var jsonContent = JsonSerializer.Serialize(asset, jsonOptions);
                request.AddStringBody(jsonContent, DataFormat.Json);

                var response = await Client.ExecuteAsync(request);

                if (!response.IsSuccessful)
                {
                    if (!string.IsNullOrWhiteSpace(response.Content))
                    {
                        try
                        {
                            var error = JsonSerializer.Deserialize<ResponseError>(response.Content, jsonOptions);

                            if (error is not null && !string.IsNullOrWhiteSpace(error.Message))
                                return error;
                        }
                        catch
                        {
                            // fall through to generic error
                        }
                    }

                    return new ResponseError
                    {
                        Message =
                            $"Asset creation failed. StatusCode: {(int)response.StatusCode} ({response.StatusCode}). Content: {response.Content}"
                    };
                }

                if (string.IsNullOrWhiteSpace(response.Content))
                {
                    return new ResponseError
                    {
                        Message = "Asset created but response body was empty."
                    };
                }

                try
                {
                    var data = JsonSerializer.Deserialize<CreateAssetResponse>(response.Content, jsonOptions);

                    if (string.IsNullOrWhiteSpace(data?.Id))
                    {
                        return new ResponseError
                        {
                            Message = $"Asset created but ID was missing. Content: {response.Content}"
                        };
                    }

                    return data.Id;
                }
                catch (Exception ex)
                {
                    return new ResponseError
                    {
                        Message = $"Failed to parse asset creation response: {ex.Message}. Content: {response.Content}"
                    };
                }
            }
            catch (Exception ex)
            {
                return new ResponseError
                {
                    Message = $"Exception occurred while creating asset: {ex.Message}"
                };
            }
        }

        /// <summary>
        /// The page size SafetyCulture uses when a request does not name one.
        /// </summary>
        public const int DefaultAssetPageSize = 50;

        /// <summary>
        /// The largest page SafetyCulture will answer with; a larger request is rejected.
        /// </summary>
        public const int MaxAssetPageSize = 100;

        /// <summary>
        /// Lists the organisation's assets, optionally narrowed by keyword, for use in typeahead
        /// pickers. Endpoint: POST /assets/v1/assets/list
        /// </summary>
        /// <param name="search">
        /// Key words to match. Every member of the body is optional, and SafetyCulture treats this
        /// as a keyword match rather than a "no filter" marker, so whitespace is sent as no search
        /// at all - an empty string is a search for nothing, which is why an unfiltered picker came
        /// back with no assets to show.
        /// </param>
        /// <param name="pageSize">Assets per page. Clamped to the 1-100 SafetyCulture accepts.</param>
        /// <param name="pageToken">The <see cref="ListAssetsResponse.NextPageToken"/> of the previous page.</param>
        /// <param name="state">
        /// Limits the results to one <see cref="AssetState"/>, e.g. only the active assets. Null
        /// returns both active and archived.
        /// </param>
        /// <param name="orderBy">How to sort the results. SafetyCulture sorts newest first by default.</param>
        /// <param name="ct"></param>
        public async Task<OneOf<ListAssetsResponse, ResponseError>> ListAssetsAsync(
            string? search = null,
            int pageSize = DefaultAssetPageSize,
            string? pageToken = null,
            string? state = null,
            AssetsOrderBy? orderBy = null,
            CancellationToken ct = default)
        {
            var request = new RestRequest("/assets/v1/assets/list", Method.Post);

            var jsonOptions = new JsonSerializerOptions
            {
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
                PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
            };

            var body = new ListAssetsRequest
            {
                Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                PageSize = Math.Clamp(pageSize, 1, MaxAssetPageSize),
                PageToken = string.IsNullOrWhiteSpace(pageToken) ? null : pageToken,
                AssetFilters = state is null ? null : [new AssetFilter { State = state }],
                OrderBy = orderBy
            };
            var jsonContent = JsonSerializer.Serialize(body, jsonOptions);
            request.AddStringBody(jsonContent, DataFormat.Json);

            var response = await Client.ExecuteAsync(request, ct);

            if (string.IsNullOrWhiteSpace(response.Content))
                return EmptyBodyError(response);

            var succeeded = (int)response.StatusCode >= 200 && (int)response.StatusCode <= 299;

            try
            {
                if (succeeded)
                    return JsonSerializer.Deserialize<ListAssetsResponse>(response.Content, jsonOptions)!;

                return JsonSerializer.Deserialize<ResponseError>(response.Content, jsonOptions)!;
            }
            catch (JsonException ex)
            {
                // One unreadable asset must not take the whole list down: the callers show the
                // reason rather than an empty picker with nothing to explain it.
                return new ResponseError
                {
                    Message =
                        $"Failed to parse the asset list response (status {(int)response.StatusCode}): {ex.Message}. Content: {response.Content}"
                };
            }
        }

        /// <summary>
        /// Lists assets a page at a time until <paramref name="limit"/> have been collected or
        /// SafetyCulture stops returning a next page token. A single call only ever answers with
        /// one page, so anything that needs more than the first 50 assets has to follow the token.
        /// </summary>
        /// <returns>
        /// The assets collected, or the first error SafetyCulture answered with. An error on a
        /// later page is returned rather than the partial list, so a half-loaded picker never
        /// reads as the whole of the organisation's assets.
        /// </returns>
        public async Task<OneOf<List<Asset>, ResponseError>> ListAllAssetsAsync(
            string? search = null,
            int limit = DefaultAssetPageSize,
            string? state = null,
            AssetsOrderBy? orderBy = null,
            CancellationToken ct = default)
        {
            if (limit <= 0)
                return new List<Asset>();

            var assets = new List<Asset>();
            string? pageToken = null;

            do
            {
                var remaining = limit - assets.Count;
                var result = await ListAssetsAsync(
                    search,
                    Math.Min(remaining, MaxAssetPageSize),
                    pageToken,
                    state,
                    orderBy,
                    ct);

                if (!result.IsT0)
                    return result.AsT1;

                var page = result.AsT0;
                if (page.Assets is { Count: > 0 })
                    assets.AddRange(page.Assets);

                pageToken = page.NextPageToken;

                // SafetyCulture keeps answering with a token on the last page of some collections,
                // so an empty page ends the walk as well as a missing token.
                if (page.Assets is null or { Count: 0 })
                    break;
            } while (!string.IsNullOrEmpty(pageToken) && assets.Count < limit && !ct.IsCancellationRequested);

            return assets.Count > limit ? assets.GetRange(0, limit) : assets;
        }

        public async Task<Asset> UpdateAsset(Asset asset)
        {
            var request = new RestRequest($"/assets/v1/assets/{asset.Id}", Method.Patch);
            var options = new JsonSerializerOptions
            {
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault
            };
            asset.TypeId = default;
            var jsonContent = JsonSerializer.Serialize(asset, options);
            request.AddBody(jsonContent);
            var response = await Client.ExecuteAsync<Asset>(request);
            return response.Data;
        }

        /// <summary>
        /// Searches for inspections (audits) matching the given filters.
        /// Endpoint: GET /audits/search
        /// This is the lightweight "Search Inspections" endpoint - it returns only
        /// audit_id/modified_at/template_id for each matching inspection, so it is
        /// suited to polling for completed or recently modified inspections and then
        /// following up with <see cref="GetInspectionAsync"/> for full detail.
        /// For bulk export of complete inspection records, use <see cref="GetInspectionDataFeedAsync"/> instead.
        /// </summary>
        /// <param name="templateId">Only return inspections created from this template.</param>
        /// <param name="modifiedAfter">Only return inspections modified after this date/time.</param>
        /// <param name="modifiedBefore">Only return inspections modified before this date/time.</param>
        /// <param name="completed">
        /// Filter by completion state: true for completed only, false for incomplete only,
        /// null (default) to return both.
        /// </param>
        /// <param name="archived">
        /// Filter by archived state: true for archived only, false for non-archived only,
        /// null (default) to return both.
        /// </param>
        /// <param name="limit">Maximum number of results to return (API default/max apply if omitted).</param>
        /// <param name="order">Sort order of results by modified_at, e.g. "asc" or "desc".</param>
        /// <returns></returns>
        public async Task<InspectionHeaderResponse> GetInspectionsAsync(string? templateId = null,
            DateTime? modifiedAfter = null, DateTime? modifiedBefore = null, bool? completed = null,
            bool? archived = null, int? limit = null, string? order = null)
        {
            var request = new RestRequest("audits/search");
            if (templateId != null)
                request.AddParameter("template", templateId);
            if (modifiedAfter != null)
                request.AddParameter("modified_after", modifiedAfter!.Value.ToString("o"));
            if (modifiedBefore != null)
                request.AddParameter("modified_before", modifiedBefore!.Value.ToString("o"));
            request.AddParameter("completed", Converter.NullableBoolToStringConverter(completed));
            request.AddParameter("archived", Converter.NullableBoolToStringConverter(archived));
            if (limit != null)
                request.AddParameter("limit", limit.Value);
            if (order != null)
                request.AddParameter("order", order);
            var response = await Client.ExecuteAsync<InspectionHeaderResponse>(request);
            return response.Data;
        }

        /// <summary>The most folders SafetyCulture returns on one page of GET directory/v1/folders.</summary>
        public const int FolderPageSize = 1500;

        private const int MaxFolderPages = 100;

        /// <summary>
        /// Every folder in the organisation, read page by page. Without ancestors they are in
        /// <see cref="FoldersResponse.Folders"/>; with ancestors in <see cref="FoldersResponse.FoldersWithAncestors"/>.
        /// Throws <see cref="SafetyCultureRequestException"/> when a page cannot be read, so a failure never
        /// reads as an organisation with no folders.
        /// </summary>
        public async Task<FoldersResponse> GetFoldersAsync(bool withAncestors = true, CancellationToken ct = default)
        {
            var all = new FoldersResponse();
            string? pageToken = null;

            for (var page = 0; page < MaxFolderPages; page++)
            {
                var request = new RestRequest("directory/v1/folders");
                request.AddQueryParameter("with_ancestors", withAncestors ? "true" : "false");
                request.AddQueryParameter("page_size", FolderPageSize);
                if (!string.IsNullOrEmpty(pageToken))
                    request.AddQueryParameter("page_token", pageToken);

                var response = await Client.ExecuteAsync(request, ct);
                var result = ReadSuccess<FoldersResponse>(response, "GET directory/v1/folders");

                all.Folders.AddRange(result.Folders);
                all.FoldersWithAncestors.AddRange(result.FoldersWithAncestors);
                all.FoldersEnabled ??= result.FoldersEnabled;

                if (string.IsNullOrEmpty(result.NextPageToken))
                    return all;

                if (result.NextPageToken == pageToken)
                    throw new SafetyCultureRequestException(
                        "SafetyCulture GET directory/v1/folders returned the same page token twice.",
                        response.StatusCode, null);

                pageToken = result.NextPageToken;
            }

            throw new SafetyCultureRequestException(
                $"SafetyCulture GET directory/v1/folders still had more pages after {MaxFolderPages}.",
                HttpStatusCode.OK, null);
        }

        /// <summary>
        /// The body of a successful response, or a <see cref="SafetyCultureRequestException"/> carrying the
        /// status and body of a failed one.
        /// </summary>
        private static T ReadSuccess<T>(RestResponse response, string operation) where T : class
        {
            if (!response.IsSuccessful)
                throw new SafetyCultureRequestException(
                    $"SafetyCulture {operation} returned {(int)response.StatusCode} ({response.StatusCode}).",
                    response.StatusCode, response.Content, response.ErrorException);

            if (string.IsNullOrWhiteSpace(response.Content))
                throw new SafetyCultureRequestException(
                    $"SafetyCulture {operation} returned {(int)response.StatusCode} with an empty body.",
                    response.StatusCode, response.Content);

            try
            {
                return JsonSerializer.Deserialize<T>(response.Content)
                       ?? throw new SafetyCultureRequestException(
                           $"SafetyCulture {operation} returned a null body.", response.StatusCode, response.Content);
            }
            catch (JsonException ex)
            {
                throw new SafetyCultureRequestException(
                    $"SafetyCulture {operation} returned a body that could not be read.",
                    response.StatusCode, response.Content, ex);
            }
        }

        public async Task<FolderResponse> UpdateFolderAsync(Guid safetyCultureFolderID, string folderDescription)
        {
            var request = new RestRequest($"directory/v1/folder/{safetyCultureFolderID}", Method.Patch);
            var body = new
            {
                name = new { val = folderDescription }
            };
            request.AddJsonBody(body);
            // execute and deserialize directly into your FolderResponse

            var response = await Client.ExecuteAsync<FolderResponse>(request);
            // you might want to check response.IsSuccessful here
            if (response is { IsSuccessful: true, Data: not null })
                return response.Data;
            throw new InvalidOperationException("Failed to update folder", response.ErrorException);
        }

        /// <summary>
        /// Moves one asset to a site, leaving every other attribute of the asset alone.
        /// Endpoint: PUT /assets/v1/assets/bulk with <c>update_mask=site</c>.
        /// </summary>
        /// <remarks>
        /// The single-asset PATCH replaces the asset's custom fields with whatever the body carries, so
        /// a body naming only the site risks clearing them. The bulk update applies only what the mask
        /// names. A site change is propagated through the asset hierarchy by a background operation on
        /// SafetyCulture's side, so the asset may show its old site for a short while after success.
        /// </remarks>
        /// <param name="assetId">The asset to move.</param>
        /// <param name="siteId">The site (a directory folder of type site) to move it to.</param>
        /// <param name="ct">Cancellation token.</param>
        public async Task<OneOf<Success, ResponseError>> SetAssetSiteAsync(Guid assetId, Guid siteId,
            CancellationToken ct = default)
        {
            var request = new RestRequest("/assets/v1/assets/bulk", Method.Put);
            request.AddStringBody(JsonSerializer.Serialize(new BulkUpdateAssetsRequest
            {
                Assets = [new BulkUpdateAsset { Id = assetId, Site = new BulkUpdateAssetSite { Id = siteId } }],
                UpdateMask = BulkUpdateAssetsRequest.SiteMask
            }), DataFormat.Json);

            var response = await Client.ExecuteAsync(request, ct);

            if (!response.IsSuccessful)
                return ReadError(response, "Setting the asset's site failed");

            if (string.IsNullOrWhiteSpace(response.Content))
                return EmptyBodyError(response);

            BulkUpdateAssetsResponse? result;
            try
            {
                result = JsonSerializer.Deserialize<BulkUpdateAssetsResponse>(response.Content);
            }
            catch (JsonException ex)
            {
                return new ResponseError
                {
                    Message = $"Could not read SafetyCulture's answer to the site change: {ex.Message}. Content: {response.Content}"
                };
            }

            var failure = result?.FailedAssets?.FirstOrDefault(x => x.Id == assetId.ToString());
            if (failure is not null)
            {
                return new ResponseError
                {
                    Code = failure.Status?.Code ?? 0,
                    Message = failure.Status?.Message ?? $"SafetyCulture refused to move asset {assetId}."
                };
            }

            return result?.UpdatedAssets?.Any(x => x.Id == assetId.ToString()) == true
                ? new Success()
                : new ResponseError
                {
                    Message = $"SafetyCulture reported neither success nor failure for asset {assetId}. Content: {response.Content}"
                };
        }

        private static ResponseError ReadError(RestResponse response, string action)
        {
            if (!string.IsNullOrWhiteSpace(response.Content))
            {
                try
                {
                    var error = JsonSerializer.Deserialize<ResponseError>(response.Content,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (error is not null && !string.IsNullOrWhiteSpace(error.Message))
                        return error;
                }
                catch (JsonException)
                {
                    // Not an error document; report the raw body below.
                }
            }

            return new ResponseError
            {
                Code = (int)response.StatusCode,
                Message = $"{action}. StatusCode: {(int)response.StatusCode} ({response.StatusCode}). Content: {response.Content}"
            };
        }

        public async Task<InspectionDataFeed> GetInspectionDataFeedAsync(DateTimeOffset? modifiedAfter,
            DateTimeOffset? modifiedBefore, bool? archived, bool? completed, bool publicWebReportLink,
            string[]? templateIds)
        {
            var request = new RestRequest("feed/inspections", Method.Get);
            if (modifiedAfter != null)
                request.AddParameter("modified_after", modifiedAfter.Value.ToString("yyyy-MM-ddTHH:mm:ssZ"));
            if (modifiedBefore != null)
                request.AddParameter("modified_before", modifiedBefore.Value.ToString("yyyy-MM-ddTHH:mm:ssZ"));
            if (templateIds != null)
                foreach (var templateId in templateIds)
                    request.AddParameter("template", templateId);
            request.AddParameter("archived", Converter.NullableBoolToStringConverter(archived));
            request.AddParameter("completed", Converter.NullableBoolToStringConverter(completed));
            request.AddParameter("web_report_link", publicWebReportLink ? "public" : "private");
            var response = await Client.ExecuteGetAsync<InspectionDataFeed>(request);
            var dataFeed = new InspectionDataFeed();
            if (response.IsSuccessful)
            {
                dataFeed = response.Data!;
            }

            while (response.IsSuccessStatusCode && response.Data!.Metadata!.RemainingRecords != 0)
            {
                request = new RestRequest(response.Data.Metadata.NextPage);
                response = await Client.ExecuteGetAsync<InspectionDataFeed>(request);
                if (response.IsSuccessful)
                    dataFeed.Data!.AddRange(response.Data!.Data!);
            }

            return dataFeed;
        }


        public async Task<TemplateDataFeed> GetTemplateDataFeedAsync(DateTimeOffset? modifiedAfter,
            DateTimeOffset? modifiedBefore, bool? archived)
        {
            var request = new RestRequest("feed/templates", Method.Get);
            if (modifiedAfter != null)
                request.AddParameter("modified_after", modifiedAfter.Value.ToString("yyyy-MM-ddTHH:mm:ssZ"));
            if (modifiedBefore != null)
                request.AddParameter("modified_before", modifiedBefore.Value.ToString("yyyy-MM-ddTHH:mm:ssZ"));
            request.AddParameter("archived", Converter.NullableBoolToStringConverter(archived));
            var response = await Client.ExecuteGetAsync<TemplateDataFeed>(request);
            var dataFeed = new TemplateDataFeed();
            if (response.IsSuccessful)
            {
                dataFeed = response.Data!;
            }

            while (response.IsSuccessStatusCode && response.Data!.Metadata!.RemainingRecords != 0)
            {
                request = new RestRequest(response.Data.Metadata.NextPage);
                response = await Client.ExecuteGetAsync<TemplateDataFeed>(request);
                if (response.IsSuccessful)
                    dataFeed.Data!.AddRange(response.Data!.Data!);
            }

            return dataFeed;
        }

        public async Task<TemplatePermissionsDataFeed> GetTemplatePermissionsDataFeedAsync(
            DateTimeOffset? modifiedAfter, DateTimeOffset? modifiedBefore, bool? archived)
        {
            var request = new RestRequest("feed/template_permissions", Method.Get);
            if (modifiedAfter != null)
                request.AddParameter("modified_after", modifiedAfter.Value.ToString("yyyy-MM-ddTHH:mm:ssZ"));
            if (modifiedBefore != null)
                request.AddParameter("modified_before", modifiedBefore.Value.ToString("yyyy-MM-ddTHH:mm:ssZ"));
            request.AddParameter("archived", Converter.NullableBoolToStringConverter(archived));
            var response = await Client.ExecuteGetAsync<TemplatePermissionsDataFeed>(request);
            var dataFeed = new TemplatePermissionsDataFeed();
            if (response.IsSuccessful)
            {
                dataFeed = response.Data!;
            }

            while (response.IsSuccessStatusCode && response.Data!.Metadata!.RemainingRecords != 0)
            {
                request = new RestRequest(response.Data.Metadata.NextPage);
                response = await Client.ExecuteGetAsync<TemplatePermissionsDataFeed>(request);
                if (response.IsSuccessful)
                    dataFeed.Data!.AddRange(response.Data!.Data!);
            }

            return dataFeed;
        }

        public async Task<GroupDataFeed> GetGroupDataFeedAsync()
        {
            var request = new RestRequest("feed/groups", Method.Get);
            var response = await Client.ExecuteGetAsync<GroupDataFeed>(request);
            var dataFeed = new GroupDataFeed();
            if (response.IsSuccessful)
            {
                dataFeed = response.Data!;
            }

            while (response.IsSuccessStatusCode && response.Data!.Metadata!.RemainingRecords != 0)
            {
                request = new RestRequest(response.Data.Metadata.NextPage);
                response = await Client.ExecuteGetAsync<GroupDataFeed>(request);
                if (response.IsSuccessful)
                    dataFeed.Data!.AddRange(response.Data!.Data!);
            }

            return dataFeed;
        }

        /// <summary>
        /// Gets all user accounts in the organisation.
        /// Endpoint: POST /users/v1/users/list
        /// </summary>
        /// <returns></returns>
        public async Task<OneOf<List<SafetyCultureUser>, ResponseError>> GetUsersAsync()
        {
            var allUsers = new List<SafetyCultureUser>();
            string? pageToken = null;

            var jsonOptions = new JsonSerializerOptions
            {
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault
            };

            do
            {
                var request = new RestRequest("/users/v1/users/list", Method.Post);
                var body = new ListUsersRequest
                {
                    ListAll = true,
                    PageToken = pageToken
                };
                var jsonContent = JsonSerializer.Serialize(body, jsonOptions);
                request.AddStringBody(jsonContent, DataFormat.Json);

                var response = await Client.ExecuteAsync(request);

                if ((int)response.StatusCode < 200 || (int)response.StatusCode > 299)
                {
                    if (string.IsNullOrWhiteSpace(response.Content))
                        return EmptyBodyError(response);

                    var error = JsonSerializer.Deserialize<ResponseError>(response.Content, jsonOptions);
                    return error!;
                }

                if (string.IsNullOrWhiteSpace(response.Content))
                    return EmptyBodyError(response);

                var data = JsonSerializer.Deserialize<ListUsersResponse>(response.Content, jsonOptions);
                if (data?.Users != null)
                    allUsers.AddRange(data.Users);

                pageToken = data?.NextPageToken;
            } while (!string.IsNullOrEmpty(pageToken));

            return allUsers;
        }

        private const int PermissionSetPageSize = 100;
        private const int PermissionSetMaxPages = 20;

        /// <summary>
        /// Lists the organisation's permission sets, following the offset paging.
        /// Endpoint: POST /permissions/v1/permission_sets
        /// </summary>
        public async Task<OneOf<List<SafetyCulturePermissionSet>, ResponseError>> GetPermissionSetsAsync()
        {
            var permissionSets = new List<SafetyCulturePermissionSet>();
            var jsonOptions = new JsonSerializerOptions { DefaultIgnoreCondition = JsonIgnoreCondition.Never };

            for (var page = 0; page < PermissionSetMaxPages; page++)
            {
                var request = new RestRequest("/permissions/v1/permission_sets", Method.Post);
                request.AddStringBody(JsonSerializer.Serialize(
                    new ListPermissionSetsRequest { Limit = PermissionSetPageSize, Offset = permissionSets.Count },
                    jsonOptions), DataFormat.Json);

                var response = await Client.ExecuteAsync(request);

                if ((int)response.StatusCode < 200 || (int)response.StatusCode > 299)
                    return ErrorFrom(response, jsonOptions);

                if (string.IsNullOrWhiteSpace(response.Content))
                    return EmptyBodyError(response);

                var (received, total) = ReadPermissionSetsPage(response.Content);
                permissionSets.AddRange(received);

                if (received.Count == 0 || total is null || permissionSets.Count >= total)
                    break;
            }

            return permissionSets;
        }

        /// <summary>
        /// Puts a user on a permission set.
        /// Endpoint: POST /permissions/v1/permission_set/assign
        /// </summary>
        public async Task<OneOf<bool, ResponseError>> AssignPermissionSetAsync(string userId, string permissionSetId)
        {
            var request = new RestRequest("/permissions/v1/permission_set/assign", Method.Post);
            request.AddStringBody(JsonSerializer.Serialize(
                new AssignPermissionSetRequest { UserIds = [userId], Id = permissionSetId }), DataFormat.Json);

            var response = await Client.ExecuteAsync(request);

            if ((int)response.StatusCode >= 200 && (int)response.StatusCode <= 299)
                return true;

            return ErrorFrom(response, new JsonSerializerOptions());
        }

        /// <summary>
        /// Every group in the organisation.
        /// Endpoint: GET /groups
        /// </summary>
        public async Task<OneOf<List<MittiGroup>, ResponseError>> GetGroupsAsync(CancellationToken ct = default)
        {
            var response = await Client.ExecuteAsync(new RestRequest("/groups"), ct);
            return ReadBody<ListGroupsResponse>(response, "Listing the groups failed")
                .MapT0(result => result.Groups);
        }

        /// <summary>
        /// The groups a user is in.
        /// Endpoint: GET /accounts/organisation/v1/accounts/user/{user_id}/groups
        /// </summary>
        public async Task<OneOf<List<MittiUserGroup>, ResponseError>> GetUserGroupsAsync(string userId,
            CancellationToken ct = default)
        {
            var request = new RestRequest(
                $"/accounts/organisation/v1/accounts/user/{Uri.EscapeDataString(userId)}/groups");
            var response = await Client.ExecuteAsync(request, ct);
            return ReadBody<UserGroupsResponse>(response, "Reading the user's groups failed")
                .MapT0(result => result.Groups);
        }

        /// <summary>
        /// Adds a user who is already in the organisation to a group.
        /// Endpoint: POST /groups/{group_id}/users/v2
        /// </summary>
        public async Task<OneOf<Success, ResponseError>> AddUserToGroupAsync(string groupId, string userId,
            CancellationToken ct = default)
        {
            var request = new RestRequest($"/groups/{Uri.EscapeDataString(groupId)}/users/v2", Method.Post);
            request.AddStringBody(JsonSerializer.Serialize(new AddUserToGroupRequest { UserId = userId }),
                DataFormat.Json);

            var response = await Client.ExecuteAsync(request, ct);
            return response.IsSuccessful ? new Success() : ReadError(response, "Adding the user to the group failed");
        }

        /// <summary>
        /// Takes a user out of a group.
        /// Endpoint: DELETE /groups/{group_id}/users/{user_id}
        /// </summary>
        public async Task<OneOf<Success, ResponseError>> RemoveUserFromGroupAsync(string groupId, string userId,
            CancellationToken ct = default)
        {
            var request = new RestRequest(
                $"/groups/{Uri.EscapeDataString(groupId)}/users/{Uri.EscapeDataString(userId)}", Method.Delete);

            var response = await Client.ExecuteAsync(request, ct);
            return response.IsSuccessful
                ? new Success()
                : ReadError(response, "Taking the user out of the group failed");
        }

        /// <summary>
        /// Makes a user a member of each folder (site, area or region). Returns each folder's status for the
        /// user, e.g. <see cref="FolderMembershipStatus.Added"/>.
        /// Endpoint: POST /directory/v1/users/folders/membership
        /// </summary>
        public async Task<OneOf<Dictionary<string, string?>, ResponseError>> AddUserToFoldersAsync(string userId,
            IReadOnlyCollection<string> folderIds, CancellationToken ct = default)
        {
            var body = new AddUsersToFoldersRequest
            {
                Assignments = folderIds.Distinct().ToDictionary(id => id, _ => new FolderUserIds { UserIds = [userId] })
            };

            var request = new RestRequest("/directory/v1/users/folders/membership", Method.Post);
            request.AddStringBody(JsonSerializer.Serialize(body), DataFormat.Json);

            var response = await Client.ExecuteAsync(request, ct);
            return ReadBody<AddUsersToFoldersResponse>(response, "Adding the user to the sites failed")
                .MapT0(result => folderIds.Distinct().ToDictionary(
                    id => id,
                    id => result.Assignments.TryGetValue(id, out var assignment)
                          && assignment.Users.TryGetValue(userId, out var status)
                        ? status
                        : null));
        }

        /// <summary>
        /// Takes a user's direct membership of a folder away. Membership inherited from a parent folder stays.
        /// Endpoint: DELETE /directory/v1/folder/{id}/users?user_ids=...
        /// </summary>
        public async Task<OneOf<Success, ResponseError>> RemoveUserFromFolderAsync(string folderId, string userId,
            CancellationToken ct = default)
        {
            var request = new RestRequest($"/directory/v1/folder/{Uri.EscapeDataString(folderId)}/users",
                Method.Delete);
            request.AddQueryParameter("user_ids", userId);

            var response = await Client.ExecuteAsync(request, ct);
            return response.IsSuccessful
                ? new Success()
                : ReadError(response, "Taking the user off the site failed");
        }

        /// <summary>
        /// The users who can see a folder: its members and the members of the folders above it.
        /// Endpoint: GET /directory/v1/folder/{id}/users
        /// </summary>
        public async Task<OneOf<List<string>, ResponseError>> GetFolderUserIdsAsync(string folderId,
            CancellationToken ct = default)
        {
            var request = new RestRequest($"/directory/v1/folder/{Uri.EscapeDataString(folderId)}/users");
            var response = await Client.ExecuteAsync(request, ct);
            return ReadBody<FolderUsersResponse>(response, "Reading the site's users failed")
                .MapT0(result => result.UserIds);
        }

        private static OneOf<T, ResponseError> ReadBody<T>(RestResponse response, string action) where T : class
        {
            if (!response.IsSuccessful)
                return ReadError(response, action);

            if (string.IsNullOrWhiteSpace(response.Content))
                return EmptyBodyError(response);

            try
            {
                var body = JsonSerializer.Deserialize<T>(response.Content);
                return body is null ? EmptyBodyError(response) : body;
            }
            catch (JsonException ex)
            {
                return new ResponseError
                {
                    Message = $"{action}: the answer could not be read ({ex.Message}). Content: {response.Content}"
                };
            }
        }

        private static ResponseError ErrorFrom(RestResponse response, JsonSerializerOptions jsonOptions)
        {
            if (string.IsNullOrWhiteSpace(response.Content))
                return EmptyBodyError(response);

            try
            {
                var error = JsonSerializer.Deserialize<ResponseError>(response.Content,
                    new JsonSerializerOptions(jsonOptions) { PropertyNameCaseInsensitive = true });

                return string.IsNullOrWhiteSpace(error?.Message)
                    ? new ResponseError
                    {
                        Message = $"SafetyCulture API returned status {(int)response.StatusCode}: {response.Content}"
                    }
                    : error;
            }
            catch (JsonException)
            {
                return new ResponseError
                {
                    Message = $"SafetyCulture API returned status {(int)response.StatusCode}: {response.Content}"
                };
            }
        }

        /// <summary>
        /// Reads a page of permission sets without depending on one exact response shape: each entry may
        /// carry its id and name directly or inside an <c>identifier</c> object, and the total may be a
        /// number or a string (protobuf writes 64-bit integers as strings).
        /// </summary>
        private static (List<SafetyCulturePermissionSet> PermissionSets, int? Total) ReadPermissionSetsPage(
            string content)
        {
            using var document = JsonDocument.Parse(content);
            var root = document.RootElement;

            var list = new List<SafetyCulturePermissionSet>();
            if (root.TryGetProperty("permission_sets", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in items.EnumerateArray())
                {
                    var source = item.TryGetProperty("identifier", out var identifier)
                                 && identifier.ValueKind == JsonValueKind.Object
                        ? identifier
                        : item;

                    var id = StringOf(source, "id");
                    if (id is null)
                        continue;

                    list.Add(new SafetyCulturePermissionSet
                    {
                        Id = id,
                        Name = StringOf(source, "name"),
                        Description = StringOf(source, "description")
                    });
                }
            }

            int? total = null;
            if (root.TryGetProperty("total_results", out var totalElement))
            {
                if (totalElement.ValueKind == JsonValueKind.Number && totalElement.TryGetInt32(out var number))
                    total = number;
                else if (totalElement.ValueKind == JsonValueKind.String
                         && int.TryParse(totalElement.GetString(), out var parsed))
                    total = parsed;
            }

            return (list, total);
        }

        private static string? StringOf(JsonElement element, string property) =>
            element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;

        public async Task<OneOf<InspectionExportResult, ResponseError>> ExportInspection(InspectionExport export)
        {
            var request = new RestRequest($"/inspection/v1/export", Method.Post);
            var options = new JsonSerializerOptions
            {
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault
            };
            var jsonContent = JsonSerializer.Serialize(export, options);
            request.AddBody(jsonContent);
            var response = await Client.ExecuteAsync(request);
            if (string.IsNullOrWhiteSpace(response.Content))
                return EmptyBodyError(response);

            if ((int)response.StatusCode >= 200 && (int)response.StatusCode <= 299)
            {
                var data = JsonSerializer.Deserialize<InspectionExportResult>(response.Content);
                return data;
            }

            var error = JsonSerializer.Deserialize<ResponseError>(response.Content);
            return error;
        }


        public async Task<OneOf<ResponseSetItem, ResponseError>> UpdateGlobalResponseSetResponse(string id,
            string responseId, ResponseSetItem responseSet)
        {
            var request = new RestRequest($"/response_sets/{id}/responses/{responseId}", Method.Put);
            var options = new JsonSerializerOptions
            {
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault
            };
            var jsonContent = JsonSerializer.Serialize(responseSet, options);
            request.AddBody(jsonContent);
            var response = await Client.ExecuteAsync(request);
            if (string.IsNullOrWhiteSpace(response.Content))
                return EmptyBodyError(response);

            if ((int)response.StatusCode >= 200 && (int)response.StatusCode <= 299)
            {
                var data = JsonSerializer.Deserialize<ResponseSetItemsResponse>(response.Content);
                return data.ResponseSet;
            }

            var error = JsonSerializer.Deserialize<ResponseError>(response.Content);
            return error;
        }

        public async Task<OneOf<ResponseSetResponse, ResponseError>> UpdateGlobalResponseSet(string id,
            IEnumerable<ResponseSetItem> responseSets)
        {
            return await UpdateGlobalResponseSet(id, new ResponseSet
            {
                Responses = responseSets.ToList()
            });
        }

        public async Task<OneOf<ResponseSetResponse, ResponseError>> UpdateGlobalResponseSet(string id,
            ResponseSet responseSet)
        {
            var request = new RestRequest($"/response_sets/{id}", Method.Put);
            var options = new JsonSerializerOptions
            {
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault
            };
            var jsonContent = JsonSerializer.Serialize(responseSet, options);
            request.AddBody(jsonContent);
            var response = await Client.ExecuteAsync(request);
            if (string.IsNullOrWhiteSpace(response.Content))
                return EmptyBodyError(response);

            if ((int)response.StatusCode >= 200 && (int)response.StatusCode <= 299)
            {
                var data = JsonSerializer.Deserialize<ResponseSetResponse>(response.Content);
                return data;
            }

            var error = JsonSerializer.Deserialize<ResponseError>(response.Content);
            return error;
        }

        public async Task<OneOf<List<SafetyCultureTemplate>, ResponseError>> GetTemplatesAsync(
            SafetyCultureTemplateFilter filter)
        {
            var request = new RestRequest($"/templates/search", Method.Get);
            if (filter.Limit != default)
                request.AddQueryParameter("limit", filter.Limit);
            if (filter.Order != default)
                request.AddQueryParameter("order", filter.Order.Value.ToString().ToLower());
            if (filter.ModifiedAfter != default)
                request.AddQueryParameter("modified_after", filter.ModifiedAfter.Value.ToString("yyyy-MM-dddd"));
            if (filter.ModifiedBefore != default)
                request.AddQueryParameter("modified_before", filter.ModifiedBefore.Value.ToString("yyyy-MM-dddd"));
            if (filter.Archived != default)
                request.AddQueryParameter("archived", filter.Archived.ToString().ToLower());
            if (filter.Owner != default)
                request.AddQueryParameter("owner", filter.Owner.Value.ToString().ToLower());

            var response = await Client.ExecuteAsync(request);
            if (string.IsNullOrWhiteSpace(response.Content))
                return EmptyBodyError(response);

            if ((int)response.StatusCode >= 200 && (int)response.StatusCode <= 299)
            {
                var data = JsonSerializer.Deserialize<SafetyCultureTemplateResponse>(response.Content);
                return data.Templates.ToList();
            }

            var error = JsonSerializer.Deserialize<ResponseError>(response.Content);
            return error;
        }

        public async Task<OneOf<IncidentRoot, ResponseError>> GetIncidentsAsync(
            SafetyCultureRequest safetyCultureRequest)
        {
            var allIncidents = new IncidentRoot
            {
                Incidents = []
            };

            string? pageToken = null;

            do
            {
                var request = new RestRequest($"/tasks/v1/incidents/list");
                if (pageToken is not null)
                    request.AddParameter("page_token", pageToken);

                var response = await Client.ExecutePostAsync<IncidentRoot>(request);

                if ((int)response.StatusCode >= 200 && (int)response.StatusCode <= 299)
                {
                    allIncidents.Incidents.AddRange(response.Data.Incidents);
                    pageToken = response.Data.NextPageToken;
                }
                else
                {
                    var error = JsonSerializer.Deserialize<ResponseError>(response.Content);
                    return error;
                }
            } while (!string.IsNullOrEmpty(pageToken));

            return allIncidents;
        }

        public async Task<bool> CreateGlobalResponseSetResponse(string responseSetId, string label, string shortLabel)
        {
            var request = new RestRequest($"/response_sets/{responseSetId}/responses", Method.Post);
            var payload = new
            {
                label,
                short_label = shortLabel // Correct property name in the JSON payload
            };

            // Serialize payload using System.Text.Json
            var jsonOptions = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
            };
            var jsonBody = JsonSerializer.Serialize(payload, jsonOptions);

            // Add JSON body
            request.AddStringBody(jsonBody, DataFormat.Json);

            // Execute the request asynchronously
            var response = await Client.ExecuteAsync(request);

            // Check for success
            return response.IsSuccessful;
        }

        public async Task<bool> DeleteGlobalResponseSetResponse(string responseSetId, string? responseId)
        {
            var request = new RestRequest($"/response_sets/{responseSetId}/responses/{responseId}", Method.Delete);

            // Execute the request asynchronously
            var response = await Client.ExecuteAsync(request);

            // Check for success
            return response.IsSuccessful;
        }

        public async Task<ResponseSet?> GetGlobalResponseSet(string responseSetId)
        {
            var request = new RestRequest($"response_sets/{responseSetId}");
            var result = await Client.ExecuteAsync<ResponseSet>(request);
            if (result.IsSuccessful)
                return result.Data;
            throw new Exception("Failed to get response set");
        }

        /// <summary>
        /// Creates a folder and returns its id. Throws <see cref="SafetyCultureRequestException"/>, carrying the
        /// status and body, when SafetyCulture refuses it or answers without one.
        /// </summary>
        public async Task<Guid> CreateFolderAsync(CreateFolderRequest folder, CancellationToken ct)
        {
            var request = new RestRequest("directory/v1/folder", Method.Post);
            request.AddJsonBody(folder);
            var response = await Client.ExecuteAsync(request, ct);

            var created = ReadSuccess<FolderResponse>(response, "POST directory/v1/folder");
            return created.Folder?.Id
                   ?? throw new SafetyCultureRequestException(
                       "SafetyCulture POST directory/v1/folder answered without a folder id.",
                       response.StatusCode, response.Content);
        }
    }
}