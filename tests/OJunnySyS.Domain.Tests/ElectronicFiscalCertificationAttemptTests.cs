using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class ElectronicFiscalCertificationAttemptTests
{
    [TestMethod]
    public void Persists_track_id_and_official_final_status_without_retaining_xml()
    {
        var attempt = CreateAttempt();
        attempt.RecordSubmission("TRACK-001", "0", "Recibido", DateTimeOffset.UtcNow);
        attempt.RecordStatus("TRACK-001", "0", "Aceptado", "Escenario validado", DateTimeOffset.UtcNow);

        Assert.AreEqual(ElectronicFiscalCertificationStatus.Accepted, attempt.Status);
        Assert.AreEqual("TRACK-001", attempt.TrackId);
        Assert.AreEqual(1, attempt.SubmissionAttempts);
        Assert.AreEqual(64, attempt.XmlSha256.Length);
        Assert.Throws<DomainException>(() => attempt.RecordSubmission("TRACK-002", null, null, DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void Rejects_mismatched_track_ids_and_invalid_scenario_identity()
    {
        var attempt = CreateAttempt();
        attempt.RecordSubmission("TRACK-001", "0", null, DateTimeOffset.UtcNow);

        Assert.Throws<DomainException>(() => attempt.RecordStatus("TRACK-OTHER", "0", "Aceptado", null, DateTimeOffset.UtcNow));
        Assert.Throws<DomainException>(() => new ElectronicFiscalCertificationAttempt(Guid.NewGuid(), "x.xml", "42",
            new string('A', 64), Guid.NewGuid()));
        Assert.Throws<DomainException>(() => new ElectronicFiscalCertificationAttempt(Guid.NewGuid(), "x.xml", "31",
            "not-a-hash", Guid.NewGuid()));
    }

    private static ElectronicFiscalCertificationAttempt CreateAttempt() => new(Guid.NewGuid(), "Escenario 31.xml", "31",
        new string('A', 64), Guid.NewGuid());
}
