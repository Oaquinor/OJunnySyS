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
        document.RecordSubmission("test", "track-1", null, null, DateTimeOffset.UtcNow);
        Assert.AreEqual(ElectronicFiscalDocumentStatus.Submitted, document.Status);
        Assert.AreEqual("track-1", document.TrackId);

        document.RecordDgiiStatus(ElectronicFiscalDocumentStatus.Accepted, "0", "Aceptado");
        Assert.AreEqual(ElectronicFiscalDocumentStatus.Accepted, document.Status);
        Assert.Throws<DomainException>(() => document.RecordDgiiStatus(ElectronicFiscalDocumentStatus.Rejected, "1", "Duplicado"));
    }

    [TestMethod]
    public void Failed_submission_can_retry_without_changing_signed_xml()
    {
        var document = CreateDocument();
        document.RecordSignature("<Signed/> ");
        document.RecordSubmission("certification", null, "timeout", "Sin respuesta", DateTimeOffset.UtcNow);
        Assert.AreEqual(ElectronicFiscalDocumentStatus.Failed, document.Status);
        document.RecordSubmission("certification", "track-2", null, null, DateTimeOffset.UtcNow);
        Assert.AreEqual(2, document.SubmissionAttempts);
        Assert.AreEqual(ElectronicFiscalDocumentStatus.Submitted, document.Status);
    }

    [TestMethod]
    public void Rejects_invalid_e_ncf_type_or_environment()
    {
        Assert.Throws<DomainException>(() => new ElectronicFiscalDocument(Guid.NewGuid(), Guid.NewGuid(), "32", "E310000000001",
            "<ECF/>", DateTimeOffset.UtcNow));
        var document = CreateDocument();
        document.RecordSignature("<Signed/>");
        Assert.Throws<DomainException>(() => document.RecordSubmission("production-ish", "track", null, null, DateTimeOffset.UtcNow));
    }

    private static ElectronicFiscalDocument CreateDocument() =>
        new(Guid.NewGuid(), Guid.NewGuid(), "31", "E310000000001", "<ECF/>", DateTimeOffset.UtcNow);
}
