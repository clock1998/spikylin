const renderMermaid = () => {
    if (!window.mermaid) {
        return;
    }

    try {
        window.mermaid.init(undefined, document.querySelectorAll('.mermaid'));
    } catch (error) {
        console.error('Mermaid render error', error);
    }
};

document.addEventListener('DOMContentLoaded', () => {
    if (window.mermaid) {
        window.mermaid.initialize({ startOnLoad: false });
        renderMermaid();
        document.body.addEventListener('htmx:afterSwap', renderMermaid);
    }
});
