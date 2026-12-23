using SettleCore.Application.Abstractions;
using SettleCore.Application.DTOs;
using SettleCore.Domain.Reconciliation;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.Application.UseCases;

public sealed class IngestionOrchestrator
{
    private readonly IReadOnlyDictionary<string, IInvoiceFileParser> _invoiceParsers;
    private readonly IReadOnlyDictionary<string, IStatementFileParser> _statementParsers;
    private readonly ISyntheticDatasetGenerator _datasetGenerator;
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly IStatementRepository _statementRepository;
    private readonly IUnitOfWork _unitOfWork;

    public IngestionOrchestrator(
        IEnumerable<IInvoiceFileParser> invoiceParsers,
        IEnumerable<IStatementFileParser> statementParsers,
        ISyntheticDatasetGenerator datasetGenerator,
        IInvoiceRepository invoiceRepository,
        IStatementRepository statementRepository,
        IUnitOfWork unitOfWork)
    {
        _invoiceParsers = invoiceParsers.ToDictionary(p => p.Format, StringComparer.OrdinalIgnoreCase);
        _statementParsers = statementParsers.ToDictionary(p => p.Format, StringComparer.OrdinalIgnoreCase);
        _datasetGenerator = datasetGenerator;
        _invoiceRepository = invoiceRepository;
        _statementRepository = statementRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<IngestionResponseDto> IngestInvoicesAsync(
        Stream stream,
        string format,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        if (!_invoiceParsers.TryGetValue(format, out IInvoiceFileParser? parser))
        {
            throw new ArgumentException($"Unsupported invoice file format '{format}'. Supported formats: csv, json.", nameof(format));
        }

        ParseResult<InternalInvoice> parsed = await parser.ParseAsync(stream, cancellationToken);
        IReadOnlySet<string> existingNumbers = await _invoiceRepository.GetExistingInvoiceNumbersAsync(cancellationToken);

        var seenNumbers = new HashSet<string>(existingNumbers, StringComparer.OrdinalIgnoreCase);
        List<InternalInvoice> toInsert = [];
        int skippedDuplicates = 0;

        foreach (InternalInvoice invoice in parsed.ValidRecords)
        {
            if (!seenNumbers.Add(invoice.InvoiceNumber))
            {
                skippedDuplicates++;
                continue;
            }

            toInsert.Add(invoice);
        }

        if (toInsert.Count > 0)
        {
            await _invoiceRepository.AddRangeAsync(toInsert, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new IngestionResponseDto(
            toInsert.Count,
            skippedDuplicates,
            0,
            parsed.Errors);
    }

    public async Task<IngestionResponseDto> IngestStatementsAsync(
        Stream stream,
        string format,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        if (!_statementParsers.TryGetValue(format, out IStatementFileParser? parser))
        {
            throw new ArgumentException($"Unsupported statement file format '{format}'. Supported formats: csv, json.", nameof(format));
        }

        ParseResult<ExternalStatementLine> parsed = await parser.ParseAsync(stream, cancellationToken);
        IReadOnlySet<StatementFingerprint> knownFingerprints =
            await _statementRepository.GetKnownFingerprintsAsync(cancellationToken);

        var seenFingerprints = new HashSet<StatementFingerprint>(knownFingerprints);
        List<ExternalStatementLine> toInsert = [];
        int skippedDuplicates = 0;

        foreach (ExternalStatementLine statement in parsed.ValidRecords)
        {
            if (!seenFingerprints.Add(statement.Fingerprint))
            {
                skippedDuplicates++;
                continue;
            }

            toInsert.Add(statement);
        }

        if (toInsert.Count > 0)
        {
            await _statementRepository.AddRangeAsync(toInsert, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new IngestionResponseDto(
            toInsert.Count,
            skippedDuplicates,
            skippedDuplicates,
            parsed.Errors);
    }

    public async Task<DemoSeedResponseDto> SeedSyntheticDemoAsync(
        int seed = 42,
        CancellationToken cancellationToken = default)
    {
        (IReadOnlyList<InternalInvoice> generatedInvoices, IReadOnlyList<ExternalStatementLine> generatedStatements) =
            _datasetGenerator.Generate(seed);

        IReadOnlySet<string> existingNumbers = await _invoiceRepository.GetExistingInvoiceNumbersAsync(cancellationToken);
        IReadOnlySet<StatementFingerprint> knownFingerprints =
            await _statementRepository.GetKnownFingerprintsAsync(cancellationToken);

        var seenNumbers = new HashSet<string>(existingNumbers, StringComparer.OrdinalIgnoreCase);
        List<InternalInvoice> newInvoices = [];
        int skippedInvoices = 0;

        foreach (InternalInvoice invoice in generatedInvoices)
        {
            if (!seenNumbers.Add(invoice.InvoiceNumber))
            {
                skippedInvoices++;
                continue;
            }

            newInvoices.Add(invoice);
        }

        var seenFingerprints = new HashSet<StatementFingerprint>(knownFingerprints);
        List<ExternalStatementLine> newStatements = [];
        int skippedStatements = 0;

        foreach (ExternalStatementLine statement in generatedStatements)
        {
            if (!seenFingerprints.Add(statement.Fingerprint))
            {
                skippedStatements++;
                continue;
            }

            newStatements.Add(statement);
        }

        if (newInvoices.Count > 0)
        {
            await _invoiceRepository.AddRangeAsync(newInvoices, cancellationToken);
        }

        if (newStatements.Count > 0)
        {
            await _statementRepository.AddRangeAsync(newStatements, cancellationToken);
        }

        if (newInvoices.Count > 0 || newStatements.Count > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new DemoSeedResponseDto(
            seed,
            newInvoices.Count,
            newStatements.Count,
            skippedInvoices,
            skippedStatements);
    }
}
