using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ShowCardStats
{
	internal sealed class VersionCheckResult
	{
		public VersionCheckResult(string displayVersion, bool updateAvailable)
		{
			DisplayVersion = displayVersion;
			UpdateAvailable = updateAvailable;
		}

		public string DisplayVersion { get; }
		public bool UpdateAvailable { get; }
	}

	internal sealed class VersionChecker
	{
		internal const string Repository = "numbereleven-a/HDT-Show-CardStats";
		private static readonly Uri LatestReleaseApiUri = new Uri("https://api.github.com/repos/" + Repository + "/releases/latest");
		private static readonly HttpClient Client = CreateClient();

		public static Uri LatestReleasePageUri { get; } = new Uri("https://github.com/" + Repository + "/releases/latest");

		public async Task<VersionCheckResult> CheckAsync(Version installedVersion, CancellationToken cancellationToken)
		{
			using(var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseApiUri))
			using(var response = await Client.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(false))
			{
				response.EnsureSuccessStatusCode();
				using(var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
				{
					var serializer = new DataContractJsonSerializer(typeof(LatestReleaseResponse));
					var release = serializer.ReadObject(stream) as LatestReleaseResponse;
					if(!ReleaseVersion.TryParseTag(release?.TagName, out var availableVersion, out var displayVersion))
						throw new FormatException("The latest release has an unsupported version tag.");
					return new VersionCheckResult(
						displayVersion,
						ReleaseVersion.IsNewer(availableVersion, installedVersion));
				}
			}
		}

		private static HttpClient CreateClient()
		{
			var client = new HttpClient
			{
				Timeout = TimeSpan.FromSeconds(15),
			};
			var version = PluginVersion.FromAssemblyVersion(typeof(VersionChecker).Assembly.GetName().Version).ToString();
			client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("ShowCardStats", version));
			client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
			client.DefaultRequestHeaders.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");
			return client;
		}

		[DataContract]
		private sealed class LatestReleaseResponse
		{
			[DataMember(Name = "tag_name")]
			public string? TagName { get; set; }
		}
	}
}
