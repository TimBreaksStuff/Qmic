CONFIG ?= release
APP := Qmic.app
BIN := $(shell swift build -c $(CONFIG) --show-bin-path)/Qmic

.PHONY: build bundle run install clean

build:
	swift build -c $(CONFIG)

# Assembles a runnable, ad-hoc-signed .app. Xcode is required for a real
# signature, notarization and App Store submission.
bundle: build
	rm -rf $(APP)
	mkdir -p $(APP)/Contents/MacOS $(APP)/Contents/Resources
	cp "$(BIN)" $(APP)/Contents/MacOS/Qmic
	cp Resources/Info.plist $(APP)/Contents/Info.plist
	printf 'APPL????' > $(APP)/Contents/PkgInfo
	codesign --force --sign - $(APP)
	@echo "built $(APP)"

run: bundle
	open $(APP)

install: bundle
	rm -rf /Applications/$(APP)
	cp -R $(APP) /Applications/
	open /Applications/$(APP)

clean:
	rm -rf .build $(APP)
