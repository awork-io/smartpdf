// The only JavaScript of the playground: Blob URLs for the PDF and one keyboard shortcut.
let pdfUrl = null;

export function createPdfUrl(bytes) {
    revokePdfUrl();
    pdfUrl = URL.createObjectURL(new Blob([bytes], { type: "application/pdf" }));
    return pdfUrl;
}

export function revokePdfUrl() {
    if (pdfUrl !== null) {
        URL.revokeObjectURL(pdfUrl);
        pdfUrl = null;
    }
}

document.addEventListener("keydown", event => {
    if (event.key === "Enter" && (event.ctrlKey || event.metaKey) && event.target.id === "json-editor") {
        event.preventDefault();
        document.getElementById("render-button").click();
    }
});
