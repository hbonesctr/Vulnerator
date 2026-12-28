#!/usr/bin/env python3
"""
Checks the STIG Details workbook and the PDF Summary produced by Test-ChecklistImport.ps1 from the synthetic files.
Usage: python verify_summary_reports.py <sample-STIG-Details.xlsx> <sample-PDF-Summary.pdf> <sample-Ports-Protocols-Services.xlsx>
           [<sample-OS-Breakdown.xlsx> <sample-User-Breakdown.xlsx>]
"""
import re
import sys

import openpyxl
from pypdf import PdfReader

DETAIL_HEADERS = [
    "STIG Name", "STIG Version", "Host Name", "IP Address", "Group(s)", "Vuln ID", "Rule ID", "STIG ID",
    "Rule Title", "Severity", "Severity Override", "Status", "Mitigated Status", "NIST SP 800-53 Rev 5 Controls",
    "CCIs", "Discussion", "Check Content", "Fix Text", "Finding Details", "Comments", "Finding Type",
    "Source File", "Last Observed",
]
SUMMARY_HEADERS = [
    "STIG Name", "STIG Version", "Hosts", "Rules Evaluated", "Open CAT I", "Open CAT II", "Open CAT III",
    "Not a Finding", "Not Applicable", "Not Reviewed", "Compliance %",
]
PPS_HEADERS = [
    "Port", "Protocol", "Service (as detected)", "Service Name", "Service Acronym", "Host Count", "Hosts",
    "IP Addresses", "Groups", "Detected By (Nessus plugins)",
]
PPS_HOST_HEADERS = [
    "Host Name", "IP Address", "Groups", "Port", "Protocol", "Service (as detected)", "Service Name",
    "Detected By (Nessus plugins)",
]
STATUSES = {"Open", "Not a Finding", "Not Applicable", "Not Reviewed", "Error"}
failures = []


def check(condition, message):
    print(("PASS " if condition else "FAIL ") + message)
    if not condition:
        failures.append(message)


def check_pps(path):
    book = openpyxl.load_workbook(path)
    check(book.sheetnames == ["Ports Protocols Services", "By Host"], "PPS sheets: %s" % book.sheetnames)
    services = book["Ports Protocols Services"]
    check([c.value for c in services[1]] == PPS_HEADERS, "PPS headers")
    rows = [r for r in services.iter_rows(min_row=2, values_only=True) if r[0] is not None]
    check(len(rows) >= 2, "PPS has service rows (%d)" % len(rows))
    check(all(str(r[0]) != "0" for r in rows), "no port 0 rows")
    ssh = [r for r in rows if str(r[0]) == "22" and r[1] == "TCP" and r[2] == "ssh"]
    check(len(ssh) == 1 and "nessushost01" in (ssh[0][6] or "").lower(), "22/TCP ssh lists nessushost01")
    check(len(ssh) == 1 and "500001" in (ssh[0][9] or ""), "22/TCP ssh shows the detecting plugin")
    by_host = book["By Host"]
    check([c.value for c in by_host[1]] == PPS_HOST_HEADERS, "PPS By Host headers")
    host_rows = [r for r in by_host.iter_rows(min_row=2, values_only=True) if r[0] is not None]
    check(sum(int(r[5]) for r in rows) == len(host_rows), "Host Count adds up to the By Host rows")


def data_rows(sheet):
    return [r for r in sheet.iter_rows(min_row=2, values_only=True) if r[0] is not None]


def check_configuration(os_path, user_path):
    book = openpyxl.load_workbook(os_path)
    check(book.sheetnames == ["OS Breakdown", "By Host"], "OS Breakdown sheets: %s" % book.sheetnames)
    systems, hosts = data_rows(book["OS Breakdown"]), data_rows(book["By Host"])
    check(hosts and sum(int(r[1]) for r in systems) == len(hosts), "OS host counts add up to the By Host rows (%d)" % len(hosts))
    check(any(r[0] == "Microsoft Windows Server 2022 Standard" and "winhost01" in r[3] for r in systems), "Windows Server 2022 lists winhost01")
    book = openpyxl.load_workbook(user_path)
    check(book.sheetnames == ["By Host", "Accounts", "Privileged Groups"], "User Breakdown sheets: %s" % book.sheetnames)
    by_host = {r[0]: r for r in data_rows(book["By Host"])}
    check([str(v) for v in by_host["winhost01"][3:10]] == ["3", "1", "3", "1", "2", "0", "0"], "winhost01 counts (%s)" % (by_host["winhost01"][3:10],))
    check(any(r[3] is None and r[11] for r in by_host.values()), "hosts without account data say so")
    accounts = data_rows(book["Accounts"])
    check(len(accounts) == 4 and not any("svc.old" in r[2] for r in accounts), "accounts of the newest scan only (%d)" % len(accounts))
    check(len(data_rows(book["Privileged Groups"])) == 4, "privileged group members")
    check(all(sheet.freeze_panes == "A2" for sheet in book), "header rows frozen")


def main(xlsx_path, pdf_path, pps_path=None, os_path=None, user_path=None):
    book = openpyxl.load_workbook(xlsx_path)
    check(book.sheetnames == ["STIG Details", "Summary by STIG"], "STIG Details sheets: %s" % book.sheetnames)
    details = book["STIG Details"]
    headers = [c.value for c in details[1]]
    check(headers == DETAIL_HEADERS, "STIG Details headers")
    rows = [r for r in details.iter_rows(min_row=2, values_only=True) if any(v is not None for v in r)]
    check(len(rows) >= 3, "STIG Details has rows (%d)" % len(rows))
    col = {h: i for i, h in enumerate(DETAIL_HEADERS)}
    check(all(r[col["Status"]] in STATUSES for r in rows), "every status is a checklist status")
    check(all((r[col["Severity"]] or "").startswith("CAT ") for r in rows), "every severity is CAT I/II/III")
    ckl_rules = [r[col["Rule ID"]] for r in rows if r[col["Finding Type"]] == "CKL"]
    check(ckl_rules and all(re.match(r"^SV-\d+r\d+_rule$", v or "") for v in ckl_rules), "checklist Rule IDs are SV-...r#_rule")
    check(any(r[col["NIST SP 800-53 Rev 5 Controls"]] for r in rows), "rows carry NIST controls")
    check(details.freeze_panes == "A2", "header row frozen (%s)" % details.freeze_panes)
    check(details.auto_filter.ref is not None and details.auto_filter.ref.startswith("A1:W"), "filter buttons on the header")
    summary = book["Summary by STIG"]
    check([c.value for c in summary[1]] == SUMMARY_HEADERS, "Summary by STIG headers")
    summary_rows = [r for r in summary.iter_rows(min_row=2, values_only=True) if r[0] is not None]
    evaluated = sum(int(r[3]) for r in summary_rows)
    check(evaluated == len(rows), "summary 'Rules Evaluated' adds up to the detail rows (%d vs %d)" % (evaluated, len(rows)))

    reader = PdfReader(pdf_path)
    text = "\n".join(page.extract_text() or "" for page in reader.pages)
    check(len(reader.pages) >= 1, "PDF has %d page(s)" % len(reader.pages))
    for expected in ["Vulnerability Summary", "Overview", "Open findings by source and severity", "Results by status",
                     "STIG compliance", "CUI//TEST MARKING", "Vulnerator 2.0"]:
        check(expected in text, "PDF contains '%s'" % expected)

    if pps_path:
        check_pps(pps_path)
    if os_path and user_path:
        check_configuration(os_path, user_path)

    if failures:
        print("%d check(s) failed" % len(failures))
        sys.exit(1)
    print("Summary reports verified.")


if __name__ == "__main__":
    main(*sys.argv[1:6])
