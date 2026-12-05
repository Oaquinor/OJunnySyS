using Microsoft.VisualStudio.TestTools.UnitTesting;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class ElectronicFiscalDocumentTests
{
    [TestMethod]
    public void Transmission_requires_signed_document_and_result_requires_track_id()
    {
        var document = CreateDocument();
        Assert.Throws<DomainException>(() => document.RecordSubmission("test", "track-1", null, null, DateTimeOffset.UtcNow));
        document.RecordSignature("<Signed/> ");
        document.BeginSubmission();
        document.RecordSubmission("test", "track-1", null, null, DateTimeOffset.UtcNow);
        Assert.AreEqual(ElectronicFiscalDocumentStatus.Submitted, document.Status);
        Assert.AreEqual("track-1", document.TrackId);

        document.RecordDgiiStatus(ElectronicFiscalDocumentStatus.Accepted, "0", "Aceptado");
        Assert.AreEqual(ElectronicFiscalDocumentStatus.Accepted, document.Status);
        Assert.Throws<DomainException>(() => document.RecordDgiiStatus(ElectronicFiscalDocumentStatus.Rejected, "1", "Duplicado"));
    }

    [TestMethod]
    public void Transmission_without_confirmation_is_not_automatically_retried()
    {
        var document = CreateDocument();
        document.RecordSignature("<Signed/> ");
        document.BeginSubmission();
        document.RecordSubmission("certification", null, "timeout", "Sin respuesta", DateTimeOffset.UtcNow);
        Assert.AreEqual(ElectronicFiscalDocumentStatus.SubmissionUnknown, document.Status);
        Assert.AreEqual(1, document.SubmissionAttempts);
        Assert.Throws<DomainException>(() => document.BeginSubmission());
    }

    [TestMethod]
    public void Unknown_transmission_can_recover_verified_track_without_another_attempt()
    {
        var document = CreateDocument();
        document.RecordSignature("<Signed/> ");
        document.BeginSubmission();
        document.RecordTransmissionUnknown("certification", "Respuesta interrumpida");

        document.RecordRecoveredTrack("DGII-TRACK-001", ElectronicFiscalDocumentStatus.Accepted,
            "1", "Aceptado", true);

        Assert.AreEqual(ElectronicFiscalDocumentStatus.Accepted, document.Status);
        Assert.AreEqual("DGII-TRACK-001", document.TrackId);
        Assert.AreEqual("1", document.ResponseCode);
        Assert.IsTrue(document.SequenceUsed);
        Assert.AreEqual(1, document.SubmissionAttempts, "Recuperar un acuse no transmite el XML otra vez.");
        Assert.Throws<DomainException>(() => document.RecordRecoveredTrack("DGII-TRACK-002",
            ElectronicFiscalDocumentStatus.Accepted, null, null, null));
    }

    [TestMethod]
    public void Unknown_transmission_rejects_unverified_or_non_final_recovery()
    {
        var document = CreateDocument();
        document.RecordSignature("<Signed/> ");
        document.BeginSubmission();
        document.RecordTransmissionUnknown("certification", "Respuesta interrumpida");

        Assert.Throws<DomainException>(() => document.RecordRecoveredTrack("DGII-TRACK-001",
            ElectronicFiscalDocumentStatus.SubmissionUnknown, null, "No encontrado", null));
        Assert.AreEqual(ElectronicFiscalDocumentStatus.SubmissionUnknown, document.Status);
        Assert.IsNull(document.TrackId);
    }

    [TestMethod]
    public void Consumer_summary_requires_synchronous_result_for_matching_ec_ncf()
    {
        var document = new ElectronicFiscalDocument(Guid.NewGuid(), Guid.NewGuid(), "32", "E320000000001",
            "<ECF/>", DateTimeOffset.UtcNow, isConsumerSummary: true);
        document.RecordSignature("<Signed/> ", "<SignedRfce/> ");
        document.BeginSubmission();
        Assert.Throws<DomainException>(() => document.RecordConsumerSummaryResult("certification", "E320000000002", "0", "Aceptado", null, true, DateTimeOffset.UtcNow));
        document.RecordConsumerSummaryResult("certification", "E320000000001", "0", "Aceptado", "Correcto", true, DateTimeOffset.UtcNow);
        Assert.AreEqual(ElectronicFiscalDocumentStatus.Accepted, document.Status);
        Assert.IsTrue(document.SequenceUsed);
        Assert.Throws<DomainException>(() => document.BeginSubmission());
    }

    [TestMethod]
    public void Rejects_invalid_e_ncf_type_or_environment()
    {
        Assert.Throws<DomainException>(() => new ElectronicFiscalDocument(Guid.NewGuid(), Guid.NewGuid(), "32", "E310000000001",
            "<ECF/>", DateTimeOffset.UtcNow));
        var document = CreateDocument();
        document.RecordSignature("<Signed/>");
        document.BeginSubmission();
        Assert.Throws<DomainException>(() => document.RecordSubmission("production-ish", "track", null, null, DateTimeOffset.UtcNow));
    }

    private static ElectronicFiscalDocument CreateDocument() =>
        new(Guid.NewGuid(), Guid.NewGuid(), "31", "E310000000001", "<ECF/>", DateTimeOffset.UtcNow);
}
