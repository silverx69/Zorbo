using System.Net;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

namespace Zorbo.Tests.Core
{
    public class CertificatesTests : IDisposable
    {
        private readonly string tempDir;

        public CertificatesTests() {
            tempDir = Path.Combine(Path.GetTempPath(), "ZorboCertTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
        }

        public void Dispose() {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }

        [Fact]
        public void Generate_CreatesPrivateAndPublicFiles_AndReturnsValidCertWithPrivateKey() {
            string pfxPath = Path.Combine(tempDir, "test.pfx");
            string cerPath = Path.Combine(tempDir, "test.pub.cer");
            const string password = "test-password-123";

            var options = new CertGenerationOptions() {
                Name = "ZorboUnitTestServer",
                Password = password,
                PrivateFile = pfxPath,
                PublicFile = cerPath,
                Address = IPAddress.Loopback,
                HostNames = ["example.local", "", null, "chat.example.local"],
                LocalAddresses = [IPAddress.IPv6Loopback, null]
            };

            using var cert = Certificates.Generate(options);

            Assert.NotNull(cert);
            Assert.True(cert.HasPrivateKey);
            Assert.Equal("CN=ZorboUnitTestServer", cert.Subject);
            Assert.True(cert.NotBefore <= DateTime.Now);
            Assert.True(cert.NotAfter > DateTime.Now.AddDays(360));

            Assert.True(File.Exists(pfxPath));
            Assert.True(File.Exists(cerPath));
            Assert.True(new FileInfo(pfxPath).Length > 0);
            Assert.True(new FileInfo(cerPath).Length > 0);

            var sanExt = cert.Extensions.FirstOrDefault(e => e.Oid?.Value == "2.5.29.17");
            Assert.NotNull(sanExt);
            string formattedSan = sanExt.Format(true);
            Assert.Contains("localhost", formattedSan);
            Assert.Contains("example.local", formattedSan);
            Assert.Contains("chat.example.local", formattedSan);

            using var publicCert = X509CertificateLoader.LoadCertificateFromFile(cerPath);
            Assert.False(publicCert.HasPrivateKey);
            Assert.Equal(cert.Thumbprint, publicCert.Thumbprint);

            using var reloaded = X509CertificateLoader.LoadPkcs12FromFile(pfxPath, password);
            Assert.True(reloaded.HasPrivateKey);
            Assert.Equal(cert.Thumbprint, reloaded.Thumbprint);
        }

        [Fact]
        public void CertGenerationOptions_DefaultCollectionsAreInitializedEmpty() {
            var options = new CertGenerationOptions();
            Assert.NotNull(options.HostNames);
            Assert.Empty(options.HostNames);
            Assert.NotNull(options.LocalAddresses);
            Assert.Empty(options.LocalAddresses);
            Assert.Null(options.Address);
            Assert.Null(options.Name);
        }

        [Theory]
        [InlineData(SslPolicyErrors.None)]
        [InlineData(SslPolicyErrors.RemoteCertificateChainErrors)]
        [InlineData(SslPolicyErrors.RemoteCertificateNameMismatch)]
        [InlineData(SslPolicyErrors.RemoteCertificateNotAvailable)]
        public void SelfSignedValidationCallback_ReturnsTrue(SslPolicyErrors errors) {
            Assert.True(Certificates.SelfSignedValidationCallback(null, null, null, errors));
        }
    }
}
