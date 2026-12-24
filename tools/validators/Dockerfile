# Pinned external validator toolchain for SmartPdf conformance tests.
# Validators are NEVER runtime dependencies of SmartPdf — test & CI only.
FROM mcr.microsoft.com/dotnet/sdk:10.0-noble

ARG VERAPDF_VERSION=1.28.2

RUN apt-get update && apt-get install -y --no-install-recommends \
        ca-certificates \
        curl \
        default-jre-headless \
        libharfbuzz-bin \
        mupdf-tools \
        poppler-utils \
        qpdf \
        unzip \
    && rm -rf /var/lib/apt/lists/*

# Install veraPDF CLI (PDF/A & PDF/UA validator)
RUN curl -fsSL "https://software.verapdf.org/releases/verapdf-installer.zip" -o /tmp/verapdf.zip \
    && unzip -q /tmp/verapdf.zip -d /tmp/verapdf \
    && INSTALLER=$(find /tmp/verapdf -name 'verapdf-install' | head -n 1) \
    && printf '<AutomatedInstallation langpack="eng"><com.izforge.izpack.panels.htmlhello.HTMLHelloPanel id="welcome"/><com.izforge.izpack.panels.target.TargetPanel id="install_dir"><installpath>/opt/verapdf</installpath></com.izforge.izpack.panels.target.TargetPanel><com.izforge.izpack.panels.packs.PacksPanel id="sdk_pack_select"><pack index="0" name="veraPDF GUI" selected="false"/><pack index="1" name="veraPDF Mac and *nix Scripts" selected="true"/><pack index="2" name="veraPDF Corpus and Validation model" selected="false"/><pack index="3" name="veraPDF Documentation" selected="false"/><pack index="4" name="veraPDF Sample Plugins" selected="false"/></com.izforge.izpack.panels.packs.PacksPanel><com.izforge.izpack.panels.install.InstallPanel id="install"/><com.izforge.izpack.panels.finish.FinishPanel id="finish"/></AutomatedInstallation>' > /tmp/verapdf-auto.xml \
    && "$INSTALLER" /tmp/verapdf-auto.xml \
    && ln -s /opt/verapdf/verapdf /usr/local/bin/verapdf \
    && rm -rf /tmp/verapdf /tmp/verapdf.zip /tmp/verapdf-auto.xml

ENV SMARTPDF_REQUIRE_VALIDATORS=true
WORKDIR /workspace
