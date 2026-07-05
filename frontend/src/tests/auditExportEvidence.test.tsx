import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { ExportEvidencePage } from "../features/audit/pages/AuditPages";
import { auditService, type AuditExportDetail, type AuditExportPreview, type AuditExportRecord } from "../services/appServices";
import { Role } from "../types/domain";
import { renderWithAuth } from "./testUtils";

const preview: AuditExportPreview = {
  recordCount: 3,
  firstSequenceNo: 101,
  lastSequenceNo: 103,
  signatureCount: 3,
  anchorCount: 1,
  estimatedFileSize: "8.2 KB",
  selectedFilters: {
    from: "2026-06-01T00:00:00Z",
    to: "2026-06-27T23:59:59Z",
    category: "Authentication",
    severity: "HIGH",
    format: "JSON",
    purpose: "Backend export test",
    caseRef: "CASE-7",
  },
};

const readyExport: AuditExportRecord = {
  exportId: "export-ready",
  reference: "EXP-READY",
  requestedBy: "AUD-0x3333",
  purpose: "Backend export test",
  caseRef: "CASE-7",
  dateRange: "#101-#103",
  records: 3,
  signatureCount: 3,
  anchorCount: 1,
  created: "2026-06-27T08:45:00Z",
  expires: "2026-07-27T08:45:00Z",
  status: "READY",
  failureReason: null,
};

const failedExport: AuditExportRecord = {
  exportId: "export-failed",
  reference: "EXP-FAILED",
  requestedBy: "AUD-0x3333",
  purpose: "Failed export test",
  caseRef: null,
  dateRange: "#201-#220",
  records: 20,
  signatureCount: 20,
  anchorCount: 2,
  created: "2026-06-28T08:45:00Z",
  expires: null,
  status: "FAILED",
  failureReason: "Export generation failed.",
};

describe("audit export evidence page", () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("loads preview, generates through backend service, and renders backend history", async () => {
    const user = userEvent.setup();
    vi.spyOn(auditService, "getExports").mockResolvedValue([readyExport, failedExport]);
    const previewExport = vi.spyOn(auditService, "previewExport").mockResolvedValue(preview);
    const generateExport = vi.spyOn(auditService, "generateExport").mockResolvedValue({
      ...readyExport,
      completed: "2026-06-27T08:45:02Z",
      filterHash: "filter-hash",
      exportFileHash: "file-hash",
    } satisfies AuditExportDetail);

    renderWithAuth(<ExportEvidencePage />, Role.Auditor);

    expect(await screen.findByText("EXP-READY")).toBeInTheDocument();
    expect(screen.getByText("EXP-FAILED")).toBeInTheDocument();
    expect(screen.getByText("FAILED")).toBeInTheDocument();
    expect(screen.queryByText("EXP-2026-001")).not.toBeInTheDocument();
    expect(screen.getAllByRole("button", { name: /^download$/i })).toHaveLength(1);

    await user.clear(screen.getByPlaceholderText(/compliance audit/i));
    await user.type(screen.getByPlaceholderText(/compliance audit/i), "Backend export test");
    await user.type(screen.getByPlaceholderText(/optional/i), "CASE-7");
    await user.selectOptions(screen.getByText(/event category/i).closest("label")!.querySelector("select")!, "Authentication");
    await user.selectOptions(screen.getByText(/minimum severity/i).closest("label")!.querySelector("select")!, "HIGH");
    await user.click(screen.getByRole("button", { name: /preview export/i }));

    expect(await screen.findByRole("heading", { name: /export preview/i })).toBeInTheDocument();
    expect(screen.getAllByText("3").length).toBeGreaterThan(0);
    expect(screen.getAllByText("#101-#103").length).toBeGreaterThan(0);
    expect(screen.queryByText("257")).not.toBeInTheDocument();
    expect(previewExport).toHaveBeenCalledWith(expect.objectContaining({
      purpose: "Backend export test",
      caseRef: "CASE-7",
      category: "Authentication",
      severity: "HIGH",
      format: "JSON",
    }));

    await user.click(screen.getByRole("button", { name: /generate tamper-evident export/i }));

    await waitFor(() => expect(generateExport).toHaveBeenCalledWith(expect.objectContaining({
      purpose: "Backend export test",
      caseRef: "CASE-7",
      category: "Authentication",
      severity: "HIGH",
      format: "JSON",
    })));
  });
});
