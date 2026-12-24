# Pinned external validator toolchain for SmartPdf conformance tests.
# Validators are NEVER runtime dependencies of SmartPdf — test & CI only.
FROM mcr.microsoft.com/dotnet/sdk:10.0-noble

# Update both together: the release is pinned by version and by the checksum of its installer zip.
ARG VERAPDF_VERSION=1.30.4
ARG VERAPDF_SHA256=04415ef3f149526a3048b9889723e81320ddf013bd891bcc7f0f297f3eadcc23
# Mustangproject CLI (Apache-2.0), the Maven Central jar. Also update both together.
ARG MUSTANG_VERSION=2.27.0
ARG MUSTANG_SHA256=b1e6b4acc5ff0ea9458d3c57f21291f2614560a10e9ac9bb47df826b5b7641b0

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
RUN curl -fsSL "https://software.verapdf.org/releases/${VERAPDF_VERSION%.*}/verapdf-greenfield-${VERAPDF_VERSION}-installer.zip" -o /tmp/verapdf.zip \
    && echo "${VERAPDF_SHA256}  /tmp/verapdf.zip" | sha256sum -c - \
    && unzip -q /tmp/verapdf.zip -d /tmp/verapdf \
    && INSTALLER=$(find /tmp/verapdf -name 'verapdf-install' | head -n 1) \
    && printf '<AutomatedInstallation langpack="eng"><com.izforge.izpack.panels.htmlhello.HTMLHelloPanel id="welcome"/><com.izforge.izpack.panels.target.TargetPanel id="install_dir"><installpath>/opt/verapdf</installpath></com.izforge.izpack.panels.target.TargetPanel><com.izforge.izpack.panels.packs.PacksPanel id="sdk_pack_select"><pack index="0" name="veraPDF GUI" selected="false"/><pack index="1" name="veraPDF Mac and *nix Scripts" selected="true"/><pack index="2" name="veraPDF Corpus and Validation model" selected="false"/><pack index="3" name="veraPDF Documentation" selected="false"/><pack index="4" name="veraPDF Sample Plugins" selected="false"/></com.izforge.izpack.panels.packs.PacksPanel><com.izforge.izpack.panels.install.InstallPanel id="install"/><com.izforge.izpack.panels.finish.FinishPanel id="finish"/></AutomatedInstallation>' > /tmp/verapdf-auto.xml \
    && "$INSTALLER" /tmp/verapdf-auto.xml \
    && ln -s /opt/verapdf/verapdf /usr/local/bin/verapdf \
    && rm -rf /tmp/verapdf /tmp/verapdf.zip /tmp/verapdf-auto.xml \
    && verapdf --version | grep -F "veraPDF ${VERAPDF_VERSION}"

# Install Mustangproject CLI (Factur-X / ZUGFeRD / XRechnung validator)
RUN mkdir -p /opt/mustang \
    && curl -fsSL "https://repo1.maven.org/maven2/org/mustangproject/Mustang-CLI/${MUSTANG_VERSION}/Mustang-CLI-${MUSTANG_VERSION}.jar" -o /opt/mustang/Mustang-CLI.jar \
    && echo "${MUSTANG_SHA256}  /opt/mustang/Mustang-CLI.jar" | sha256sum -c - \
    && printf '#!/bin/sh\nexec java -jar /opt/mustang/Mustang-CLI.jar "$@"\n' > /usr/local/bin/mustang \
    && chmod 0755 /usr/local/bin/mustang \
    && mustang --help | grep -F -- "--action"

ENV SMARTPDF_REQUIRE_VALIDATORS=true
WORKDIR /workspace
