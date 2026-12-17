// Facts.java - fact-only answers for tools/ci/rea-runner.ts (docs/1022 §5). Read-only. One headless run answers every native
// query of one request (one JVM and project open instead of one per query). It writes addresses, names, counts, sizes and
// FNV-1a hashes only: never instructions, decompiled text or bytes. The runner re-checks every field and redacts anything
// code-like as a second layer. Patterns taken from XrefsTo.java (references), CallerTree.java (name or address), CallGraphExport.java
// (callers / callees) and StringXrefs.java (defined strings); FNV-1a 32 as tools/port-fingerprints.ts fnv32.
// Args: <queryFile> <outFile>. queryFile: one query per line, "<n>\t<type>\t<arg>[\t<arg2>]", already validated by the runner.
// outFile lines: "Q\t<n>\t<type>" then "R\t<n>\t<field>..." rows (at most 200 per query, then "T\t<n>" = truncated) or "E\t<n>\t<reason>".
//   xrefs <0xaddr|symbol>         R from  refType  function  functionEntry
//   callers <0xaddr>              R callerEntry  callerName  callSites
//   callees <0xaddr>              R calleeEntry  calleeName
//   function-bounds <0xaddr>      R entry  end  size  name
//   string-refs <text>            R stringAddr  from  function  functionEntry     (defined strings containing the text, case-sensitive)
//   bytes-hash <0xaddr> <len>     R addr  len  fnv1a32   (len 16..4096; E "length out of range" otherwise)
// Headless: -process TS3W.exe -noanalysis -readOnly -scriptPath tools/ghidra -postScript Facts.java <queryFile> <outFile>
// @category Sims3
import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.*;
import ghidra.program.model.symbol.*;
import java.io.PrintWriter;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.*;

public class Facts extends GhidraScript {
    static final int CAP = 200;
    PrintWriter out;
    int rows;

    String hex(Address a) { return a == null ? "-" : String.format("0x%08X", a.getOffset()); }
    String name(Function f) { return f == null ? "-" : f.getName(); }
    boolean row(String n, String... f) {
        if (rows >= CAP) return false;
        out.print("R\t" + n);
        for (String s : f) out.print("\t" + s.replace('\t', ' ').replace('\n', ' ').replace('\r', ' '));
        out.println();
        rows++;
        return true;
    }
    Address addrOf(String s) {
        if (s.startsWith("0x")) return toAddr(Long.decode(s));
        for (Symbol sym : currentProgram.getSymbolTable().getSymbols(s)) return sym.getAddress();
        return null;
    }

    @Override
    protected void run() throws Exception {
        String[] a = getScriptArgs();
        List<String> qs = Files.readAllLines(Path.of(a[0]));
        try (PrintWriter w = new PrintWriter(a[1], "UTF-8")) {
            out = w;
            for (String q : qs) {
                String[] p = q.split("\t");
                if (p.length < 3) continue;
                String n = p[0], type = p[1];
                out.println("Q\t" + n + "\t" + type);
                rows = 0;
                boolean full = true;
                try {
                    switch (type) {
                        case "xrefs": {
                            Address t = addrOf(p[2]);
                            if (t == null) { out.println("E\t" + n + "\tnot found"); continue; }
                            for (Reference r : getReferencesTo(t)) {
                                Function f = getFunctionContaining(r.getFromAddress());
                                if (!(full = row(n, hex(r.getFromAddress()), r.getReferenceType().getName(), name(f), f == null ? "-" : hex(f.getEntryPoint())))) break;
                            }
                            break;
                        }
                        case "callers": {
                            Function f = getFunctionAt(addrOf(p[2]));
                            if (f == null) { out.println("E\t" + n + "\tno function at that address"); continue; }
                            Map<Function, Integer> sites = new TreeMap<>(Comparator.comparingLong(x -> x.getEntryPoint().getOffset()));
                            for (Reference r : getReferencesTo(f.getEntryPoint())) {
                                if (!r.getReferenceType().isCall()) continue;
                                Function c = getFunctionContaining(r.getFromAddress());
                                if (c != null) sites.merge(c, 1, Integer::sum);
                            }
                            for (Map.Entry<Function, Integer> e : sites.entrySet())
                                if (!(full = row(n, hex(e.getKey().getEntryPoint()), name(e.getKey()), String.valueOf(e.getValue())))) break;
                            break;
                        }
                        case "callees": {
                            Function f = getFunctionAt(addrOf(p[2]));
                            if (f == null) { out.println("E\t" + n + "\tno function at that address"); continue; }
                            List<Function> cs = new ArrayList<>(f.getCalledFunctions(monitor));
                            cs.sort(Comparator.comparingLong(x -> x.getEntryPoint().getOffset()));
                            for (Function c : cs) if (!(full = row(n, hex(c.getEntryPoint()), name(c)))) break;
                            break;
                        }
                        case "function-bounds": {
                            Function f = getFunctionContaining(addrOf(p[2]));
                            if (f == null) { out.println("E\t" + n + "\tno function contains that address"); continue; }
                            row(n, hex(f.getBody().getMinAddress()), hex(f.getBody().getMaxAddress()), String.valueOf(f.getBody().getNumAddresses()), name(f));
                            break;
                        }
                        case "string-refs": {
                            String text = p[2];
                            outer:
                            for (Data d : currentProgram.getListing().getDefinedData(true)) {
                                if (!d.hasStringValue() || !String.valueOf(d.getValue()).contains(text)) continue;
                                for (Reference r : getReferencesTo(d.getAddress())) {
                                    Function f = getFunctionContaining(r.getFromAddress());
                                    if (!(full = row(n, hex(d.getAddress()), hex(r.getFromAddress()), name(f), f == null ? "-" : hex(f.getEntryPoint())))) break outer;
                                }
                            }
                            break;
                        }
                        case "bytes-hash": {
                            Address at = addrOf(p[2]);
                            int len = Integer.parseInt(p[3]);
                            // the runner already holds len to 16..4096 and refuses overlapping windows (docs/1022 §5); this is the second fence
                            if (len < 16 || len > 4096) { out.println("E\t" + n + "\tlength out of range"); continue; }
                            byte[] b = getBytes(at, len);
                            int h = 0x811c9dc5;
                            for (byte x : b) { h ^= (x & 0xff); h *= 0x01000193; }
                            row(n, hex(at), String.valueOf(len), String.format("%08x", h));
                            break;
                        }
                        default:
                            out.println("E\t" + n + "\tunknown query type");
                    }
                } catch (Exception ex) {
                    out.println("E\t" + n + "\tlookup failed");
                }
                if (!full) out.println("T\t" + n);
            }
        }
        println("> Facts done -> " + a[1]);
    }
}
