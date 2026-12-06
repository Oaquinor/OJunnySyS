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
    public void Maps_DGII_conditional_acceptance_to_a_final_accepted_status()
    {
        var attempt = CreateAttempt();
        attempt.RecordSubmission("TRACK-COND", "0", "Recibido", DateTimeOffset.UtcNow);

        attempt.RecordStatus("TRACK-COND", "0", "Aceptado Condicional", "Revisar datos informativos", DateTimeOffset.UtcNow);

        Assert.AreEqual(ElectronicFiscalCertificationStatus.AcceptedWithObservations, attempt.Status);
        Assert.AreEqual("Revisar datos informativos", attempt.ResponseMessage);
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

    [TestMethod]
    public void Recovers_failed_submission_from_certecf_track_id_without_counting_a_new_transmission()
    {
        var attempt = CreateAttempt();
        attempt.RecordTransportFailure("No se confirmó la respuesta DGII.");

        attempt.RecordRecoveredStatus("TRACK-RECOVERED", "TRACK-RECOVERED", "0", "Procesando", "En revisión", DateTimeOffset.UtcNow);

        Assert.AreEqual(ElectronicFiscalCertificationStatus.Processing, attempt.Status);
        Assert.AreEqual("TRACK-RECOVERED", attempt.TrackId);
        Assert.AreEqual(1, attempt.SubmissionAttempts);
        Assert.IsNotNull(attempt.LastCheckedAtUtc);
    }

    [TestMethod]
    public void Recovers_prepared_submission_interrupted_before_response_was_recorded()
    {
        var attempt = CreateAttempt();

        attempt.RecordRecoveredStatus("TRACK-INTERRUPTED", "TRACK-INTERRUPTED", "0", "Procesando", "En revisión", DateTimeOffset.UtcNow);

        Assert.AreEqual(ElectronicFiscalCertificationStatus.Processing, attempt.Status);
        Assert.AreEqual("TRACK-INTERRUPTED", attempt.TrackId);
        Assert.AreEqual(0, attempt.SubmissionAttempts);
    }

    [TestMethod]
    public void Does_not_mutate_failed_attempt_when_recovered_track_id_does_not_match_dgii()
    {
        var attempt = CreateAttempt();
        attempt.RecordTransportFailure("No se confirmó la respuesta DGII.");

        Assert.Throws<DomainException>(() => attempt.RecordRecoveredStatus("TRACK-ONE", "TRACK-TWO", "0", "Aceptado", null, DateTimeOffset.UtcNow));

        Assert.AreEqual(ElectronicFiscalCertificationStatus.Failed, attempt.Status);
        Assert.IsNull(attempt.TrackId);
    }

    [TestMethod]
    public void Stores_immediate_DGII_result_for_commercial_approval_without_a_track_id()
    {
        var attempt = new ElectronicFiscalCertificationAttempt(Guid.NewGuid(), "ACECF.xml", "ACECF",
            new string('C', 64), Guid.NewGuid());
        var occurredAt = DateTimeOffset.UtcNow;

        attempt.RecordImmediateResult("1", "1", "Aprobación comercial aprobada", occurredAt);

        Assert.AreEqual(ElectronicFiscalCertificationStatus.Accepted, attempt.Status);
        Assert.IsNull(attempt.TrackId);
        Assert.AreEqual(1, attempt.SubmissionAttempts);
        Assert.AreEqual(occurredAt.ToUniversalTime(), attempt.SubmittedAtUtc);
        Assert.AreEqual(occurredAt.ToUniversalTime(), attempt.LastCheckedAtUtc);
        Assert.Throws<DomainException>(() => attempt.RecordImmediateResult("1", "1", "duplicate", occurredAt));
    }

    [TestMethod]
    public void Maps_immediate_commercial_rejection_and_unknown_status_safely()
    {
        var rejected = new ElectronicFiscalCertificationAttempt(Guid.NewGuid(), "ACECF.xml", "ACECF",
            new string('D', 64), Guid.NewGuid());
        var unknown = new ElectronicFiscalCertificationAttempt(Guid.NewGuid(), "ACECF.xml", "ACECF",
            new string('E', 64), Guid.NewGuid());

        rejected.RecordImmediateResult("2", "2", "Aprobación comercial rechazada", DateTimeOffset.UtcNow);
        unknown.RecordImmediateResult("9", "9", "Estado desconocido", DateTimeOffset.UtcNow);

        Assert.AreEqual(ElectronicFiscalCertificationStatus.Rejected, rejected.Status);
        Assert.AreEqual(ElectronicFiscalCertificationStatus.Failed, unknown.Status);
    }

    private static ElectronicFiscalCertificationAttempt CreateAttempt() => new(Guid.NewGuid(), "Escenario 31.xml", "31",
        new string('A', 64), Guid.NewGuid());
}
