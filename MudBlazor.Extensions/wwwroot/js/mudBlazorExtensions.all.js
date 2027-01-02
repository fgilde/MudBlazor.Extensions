class MudExCapture {
    static recordings = {};
    static _preselected = {};

    static setText(videoElement, text) {
        videoElement = MudExObserver.getElement(videoElement);
        const canvas = document.createElement('canvas');
        const context = canvas.getContext('2d');
        canvas.width = 640;
        canvas.height = 480;

        context.fillStyle = 'black';
        context.fillRect(0, 0, canvas.width, canvas.height);
        context.font = '48px Arial';
        context.fillStyle = 'white';
        context.translate(canvas.width / 2, canvas.height / 2);
        context.rotate(-Math.PI / 4);
        context.textAlign = 'center';
        context.fillText(text, 0, 0);

        const stream = canvas.captureStream(30); // 30 fps
        if (videoElement && typeof videoElement.play === 'function') {
            videoElement.autoplay = true;
            videoElement.muted = true;
            videoElement.srcObject = stream;
            videoElement.play();
        }
    }

    static switchSrcObject(videoElement1, videoElement2, condition) {
        const element1 = MudExObserver.getElement(videoElement1);
        const element2 = MudExObserver.getElement(videoElement2);
        if (element1 && element2 && condition) {
            var srcObject1 = element1.srcObject;
            element1.srcObject = element2.srcObject;
            element2.srcObject = srcObject1;
        }
    }

    static async selectCaptureSource(captureMediaOptions, videoElementForPreview) {
        try {
            var captureMediaOptionsWithoutNullProperties = this.removeOptionsWithoutNullProperties(captureMediaOptions);
            var stream = null;
            if (captureMediaOptions.video?.deviceId)
                stream = await navigator.mediaDevices.getUserMedia(this.prepareVideoConstraints(captureMediaOptions.video.deviceId, captureMediaOptions.video));
            else if (captureMediaOptions.audio?.deviceId)
                stream = await navigator.mediaDevices.getUserMedia(this.prepareAudioConstraints(captureMediaOptions.audio.deviceId, captureMediaOptions.audio));
            else
                stream = await navigator.mediaDevices.getDisplayMedia(captureMediaOptionsWithoutNullProperties);

            const selectedTrack = stream.getVideoTracks()[0];
            const element = MudExObserver.getElement(videoElementForPreview);
            if (element && typeof element.play === 'function') {
                element.autoplay = true;
                element.muted = true;
                element.srcObject = stream;
                element.play();
            }
            //stream.getTracks().forEach(track => track.stop());
            this._preselected[selectedTrack.id] = stream;
            return {
                id: selectedTrack.id,
                label: selectedTrack.label,
                kind: selectedTrack.kind,
                deviceId: selectedTrack.getSettings().deviceId,
                stats: selectedTrack.stats,
                enabled: selectedTrack.enabled,
                muted: selectedTrack.muted,
                readyState: selectedTrack.readyState
            };
        } catch (err) {
            console.error("Error selecting capture source", err);
            return null;
        }
    }

    static stopPreviewCapture(trackId) {
        const stream = this._preselected[trackId];
        if (stream) {
            stream.getTracks().forEach(track => track.stop());
            delete this._preselected[trackId];
        }
    }

    static async takePhoto(options, callback) {
        const id = this.generateUniqueId();

        console.warn('PHOTO TAKER');
        const capture = await this.setupCapture(options, id, callback);
        await new Promise(resolve => setTimeout(resolve, 10));
        this.recordings[id] = capture;

        const result = {};
        const contentType = 'image/png';

        if (capture.screenStream) {
            result.captureData = await this.captureImageFromStream(capture.screenStream, contentType);
        }
        if (capture.cameraStream) {
            result.cameraData = await this.captureImageFromStream(capture.cameraStream, contentType);
        }

        if (result.captureData && result.cameraData) {
            result.combinedData = await this.combineCapturedImages(result.captureData, result.cameraData, options, contentType);
        }
        
       // result.combinedData = await this.captureImageFromStream(capture.combinedStream, contentType);
        result.options = options;
        result.captureId = id;
        this.stopCapture(id, callback);
        if (callback && callback.invokeMethodAsync) {
            callback.invokeMethodAsync('Invoke', result);
        }
        return id;
    }

    static async startCapture(options, callback) {
        
        if (options.takePhoto) {
            return await this.takePhoto(options, callback);
        }

        const id = this.generateUniqueId();
        const capture = await this.setupCapture(options, id, callback);
        capture.recorders.forEach(recorder => {
            setTimeout(() => { recorder.start(); }, 1);
        });
        this.recordings[id] = capture;

        return id;
    }

    static stopCapture(id, callback) {
        if (callback && callback['invokeMethodAsync']) {
            callback.invokeMethodAsync('OnStopped', id);
        }
        const recording = this.recordings[id];
        if (recording) {
            recording.recorders.forEach(recorder => {
                try {
                    recorder.stop();
                } catch (e) { }
            });
            const borrowed = recording.borrowedTracks || [];
            recording.streams.forEach(stream => {
                if (stream && typeof stream.getTracks === 'function') {
                    stream.getTracks().forEach(track => {
                        // a borrowed track belongs to the caller's preview, stopping it would kill that too
                        if (borrowed.indexOf(track) !== -1) {
                            return;
                        }
                        try {
                            track.stop();
                        } catch (e) { }
                    });
                }
            });
            if (recording.audioContext) {
                try {
                    recording.audioContext.close();
                } catch (e) { }
            }
            delete this.recordings[id];
        }
        this._preselected[id] = null;
        delete this._preselected[id];
    }

    static removeOptionsWithoutNullProperties(captureMediaOptions) {
        var captureMediaOptionsWithoutNullProperties = {};
        for (var key in captureMediaOptions) {
            if (Object.prototype.hasOwnProperty.call(captureMediaOptions, key)) {
                if (captureMediaOptions[key] !== null) {
                    captureMediaOptionsWithoutNullProperties[key] = captureMediaOptions[key];
                }
            }
        }
        return captureMediaOptionsWithoutNullProperties;
    }

    static prepareAudioConstraints(deviceId, constraints) {
        return this.constraintsAsMediaOptions(deviceId, constraints, 'audio');
    }

    static prepareVideoConstraints(deviceId, constraints) {
        return this.constraintsAsMediaOptions(deviceId, constraints, 'video');
    }

    static constraintsAsMediaOptions(deviceId, constraints, section) {
        const constraintsCopy = constraints ? { ...constraints } : {};
        deviceId = deviceId || constraintsCopy.deviceId;

        const result = {};
        result[section] = { ...constraintsCopy };
        result[section].deviceId = deviceId && deviceId !== 'default' ? { exact: deviceId } : undefined;

        return result;
    }

    static async setupCapture(options, id, callback) {
        var captureMediaOptionsWithoutNullProperties = this.removeOptionsWithoutNullProperties(options.captureMediaOptions);
        options.contentType = options.contentType || 'video/webm; codecs=vp9';
        const audioContentType = options.audioContentType || 'audio/webm';
        if (!options.captureScreen && !options.videoDevice && !options.videoSource && !options.videoConstraints?.deviceId) {
            // if only audio is captured, set content type to audio
            options.contentType = audioContentType;
        }

        const streams = {
            screen: null,
            camera: null,
            audio: null,
            systemAudio: null,
            audioContext: null
        };

        // Streams that were opened by selectCaptureSource and are only borrowed for this capture.
        // With keepSourceStreamsAlive their tracks survive stopCapture, so a preview keeps running.
        const borrowedTracks = [];
        const borrow = stream => {
            if (stream && options.keepSourceStreamsAlive) {
                stream.getTracks().forEach(track => borrowedTracks.push(track));
            }
            return stream;
        };

        if (options.captureScreen) {
            try {
                let screenStream;
                if (options.screenSource && this._preselected[options.screenSource.id]) {
                    screenStream = this._preselected[id] = borrow(this._preselected[options.screenSource.id]);
                    delete this._preselected[options.screenSource.id];
                }
                else {
                    screenStream = await navigator.mediaDevices.getDisplayMedia(captureMediaOptionsWithoutNullProperties);
                }
                streams.screen = new MediaStream(screenStream.getVideoTracks());

                const systemAudioTracks = screenStream.getAudioTracks();
                if (systemAudioTracks.length > 0) {
                    streams.systemAudio = new MediaStream(systemAudioTracks);
                }
            } catch (error) {
                console.warn('System Audio konnte nicht erfasst werden:', error);
            }
        }

        // Camera Stream from an already opened source (selectCaptureSource), same idea as screenSource
        if (options.videoSource && this._preselected[options.videoSource.id]) {
            const cameraStream = borrow(this._preselected[options.videoSource.id]);
            delete this._preselected[options.videoSource.id];
            streams.camera = new MediaStream(cameraStream.getVideoTracks());

            const cameraAudioTracks = cameraStream.getAudioTracks();
            if (cameraAudioTracks.length > 0 && !streams.systemAudio) {
                streams.systemAudio = new MediaStream(cameraAudioTracks);
            }
        }
        // Camera Stream
        else if (options.videoDevice) {
            let videoDeviceId = typeof options.videoDevice === 'string'
                ? options.videoDevice
                : options.videoDevice?.deviceId;

            const constraints = typeof options.videoDevice === 'string' ? {} : options.videoDevice;

            const videoParam = this.prepareVideoConstraints(videoDeviceId, constraints);

            try {
                streams.camera = await navigator.mediaDevices.getUserMedia(videoParam);

            } catch (e) {
                console.error('Error while accessing the camera:', e);
            }
        }

        // Audio Streams
        const audioStreams = await this.getAudioStreams(options.audioDevices);
        // Audio Streams mischen
        const { stream: mixedAudioStream, audioContext } = this.mixAudioStreams(audioStreams);
        streams.audio = mixedAudioStream;
        streams.audioContext = audioContext;

        // Canvas Picture-in-Picture Setup
        const { combinedStream, canvas } = this.createCombinedStream(streams, options, id);

        // Chunks
        const chunks = {
            screen: [],
            camera: [],
            audio: [],
            systemAudio: [],
            combined: []
        };

        const recorders = [];

        // Main recorder
        if (streams.screen) {
            const screenRecorder = new MediaRecorder(streams.screen, { mimeType: options.contentType });
            screenRecorder.ondataavailable = event => chunks.screen.push(event.data);
            recorders.push(screenRecorder);
        }

        // System Audio Recorder
        if (streams.systemAudio) {
            const systemAudioRecorder = new MediaRecorder(streams.systemAudio, { mimeType: audioContentType });
            systemAudioRecorder.ondataavailable = event => chunks.systemAudio.push(event.data);
            recorders.push(systemAudioRecorder);
        }

        // Cam Recorder
        if (streams.camera) {
            const cameraRecorder = new MediaRecorder(streams.camera, { mimeType: options.contentType });
            cameraRecorder.ondataavailable = event => chunks.camera.push(event.data);
            recorders.push(cameraRecorder);
        }

        // Mic Audio Recorder
        if (streams.audio) {
            const audioRecorder = new MediaRecorder(streams.audio, { mimeType: audioContentType });
            audioRecorder.ondataavailable = event => chunks.audio.push(event.data);
            recorders.push(audioRecorder);
        }

        // Combined Recorder
        if (combinedStream) {
            const combinedRecorder = new MediaRecorder(combinedStream, { mimeType: options.contentType });
            combinedRecorder.ondataavailable = event => chunks.combined.push(event.data);
            combinedRecorder.onstop = async () => {
                if (canvas && canvas.stream) {
                    canvas.stream.getTracks().forEach(track => track.stop());
                }
                await this.saveVideoData(chunks, callback, id, options);
            };
            recorders.push(combinedRecorder);
        }
        const result = {
            streams: Object.values(streams).filter(stream => stream !== null),
            borrowedTracks,
            recorders,
            screenStream: streams.screen,
            cameraStream: streams.camera,
            audioStream: streams.audio,
            systemAudioStream: streams.systemAudio,
            combinedStream,
            canvas,
            audioContext: streams.audioContext
        };

        if (result.screenStream) {
            result.screenStream.addEventListener("inactive", () => {
                this.stopCapture(id, callback);
            });
            result.screenStream.getVideoTracks()[0].addEventListener("ended", () => {
                this.stopCapture(id, callback);
            });
        }

        return result;
    }

    static async combineCapturedImages(screenData, cameraData, options, contentType = 'image/png') {
        return new Promise(async (resolve, reject) => {
            const baseImg = new Image();
            baseImg.src = screenData.blobUrl;
            const overlayImg = new Image();
            overlayImg.src = cameraData.blobUrl;

            await Promise.all([
                new Promise(r => { baseImg.onload = r; }),
                new Promise(r => { overlayImg.onload = r; })
            ]);

            const canvas = document.createElement('canvas');
            canvas.width = baseImg.width;
            canvas.height = baseImg.height;
            const ctx = canvas.getContext('2d');

            ctx.drawImage(baseImg, 0, 0, canvas.width, canvas.height);
            const overlayRect = this.calculateOverlayPosition(options, canvas.width, canvas.height);
            ctx.drawImage(overlayImg, overlayRect.x, overlayRect.y, overlayRect.width, overlayRect.height);
            const combined = await this.captureImageFromCanvas(canvas, contentType);
            resolve(combined);
        });
    }


    static calculateOverlayPosition(options, canvasWidth, canvasHeight) {
        let x = 0, y = 0, overlayWidth, overlayHeight;
        try {
            const sizeObj = typeof options.overlaySize === 'string'
                ? JSON.parse(options.overlaySize)
                : options.overlaySize;
            overlayWidth = sizeObj.width.cssValue.includes('%')
                ? (canvasWidth * parseFloat(sizeObj.width.cssValue) / 100)
                : parseFloat(sizeObj.width.cssValue);
            overlayHeight = sizeObj.height.cssValue.includes('%')
                ? (canvasHeight * parseFloat(sizeObj.height.cssValue) / 100)
                : parseFloat(sizeObj.height.cssValue);
        } catch (e) {
            overlayWidth = canvasWidth * 0.2;
            overlayHeight = (canvasWidth * 0.2) * (9 / 16);
        }

        if (options.overlayPosition === 'Custom' && options.overlayCustomPosition) {
            try {
                const customPos = typeof options.overlayCustomPosition === 'string'
                    ? JSON.parse(options.overlayCustomPosition)
                    : options.overlayCustomPosition;
                x = customPos.left.cssValue.includes('%')
                    ? (canvasWidth * parseFloat(customPos.left.cssValue) / 100)
                    : parseFloat(customPos.left.cssValue);
                y = customPos.top.cssValue.includes('%')
                    ? (canvasHeight * parseFloat(customPos.top.cssValue) / 100)
                    : parseFloat(customPos.top.cssValue);
            } catch (e) {
                console.warn('Fehler beim Parsen der Custom Position:', e);
                x = 20;
                y = canvasHeight - overlayHeight - 20;
            }
        } else {
            switch (options.overlayPosition) {
                case 'Center':
                    x = (canvasWidth - overlayWidth) / 2;
                    y = (canvasHeight - overlayHeight) / 2;
                    break;
                case 'CenterLeft':
                    x = 20;
                    y = (canvasHeight - overlayHeight) / 2;
                    break;
                case 'CenterRight':
                    x = canvasWidth - overlayWidth - 20;
                    y = (canvasHeight - overlayHeight) / 2;
                    break;
                case 'TopCenter':
                    x = (canvasWidth - overlayWidth) / 2;
                    y = 20;
                    break;
                case 'TopLeft':
                    x = 20;
                    y = 20;
                    break;
                case 'TopRight':
                    x = canvasWidth - overlayWidth - 20;
                    y = 20;
                    break;
                case 'BottomCenter':
                    x = (canvasWidth - overlayWidth) / 2;
                    y = canvasHeight - overlayHeight - 20;
                    break;
                case 'BottomLeft':
                    x = 20;
                    y = canvasHeight - overlayHeight - 20;
                    break;
                case 'BottomRight':
                default:
                    x = canvasWidth - overlayWidth - 20;
                    y = canvasHeight - overlayHeight - 20;
                    break;
            }
        }
        return { x, y, width: overlayWidth, height: overlayHeight };
    }


    static createCombinedStream(streams, options, id) {
        const { screen, camera, audio, systemAudio, audioContext } = streams;
        const audioStreamsToMix = [audio, systemAudio].filter(s => s);
        const { stream: mixedAudioStream } = this.mixAudioStreams(audioStreamsToMix);
        streams.audioContext = audioContext;

        // Wenn wir keine visuellen Streams haben, kombiniere nur Audio
        if (!screen && !camera) {
            return {
                combinedStream: mixedAudioStream,
                canvas: null
            };
        }

        // Wenn wir nur einen visuellen Stream haben
        if (!screen || !camera) {
            const videoStream = screen || camera;
            return {
                combinedStream: this.combineStreams(videoStream, mixedAudioStream),
                canvas: null
            };
        }

        // Picture-in-Picture Setup für Screen + Camera
        const canvas = document.createElement('canvas');
        const ctx = canvas.getContext('2d');

        // Screen-Größe als Basis verwenden
        const screenTrack = screen.getVideoTracks()[0];
        const settings = screenTrack.getSettings();
        canvas.width = settings.width;
        canvas.height = settings.height;

        // Video-Elemente für beide Streams
        const mainVideo = document.createElement('video');
        const overlayVideo = document.createElement('video');

        const useVideoDeviceAsOverlay = options.overlaySource === 'VideoDevice';
        mainVideo.srcObject = useVideoDeviceAsOverlay ? screen : camera;
        overlayVideo.srcObject = useVideoDeviceAsOverlay ? camera : screen;
        mainVideo.play();
        overlayVideo.play();

        // Frame Rate einstellen
        const frameRate = options.frameRate || 30;
        const frameInterval = 1000 / frameRate;

        // Optimiertes Picture-in-Picture Rendering
        let lastDrawTime = 0;
        const draw = (timestamp) => {
            if (!this.recordings[id]) {
                return;
            }
            if (!lastDrawTime || (timestamp - lastDrawTime) >= frameInterval) {
                lastDrawTime = timestamp;
                ctx.drawImage(mainVideo, 0, 0, canvas.width, canvas.height);
                const overlay = this.calculateOverlayPosition(options, canvas.width, canvas.height);
                ctx.drawImage(overlayVideo, overlay.x, overlay.y, overlay.width, overlay.height);
            }
            requestAnimationFrame(draw);
        };
        requestAnimationFrame(draw);

        // Erzeuge den Canvas-Stream mit der gewünschten Framerate
        const canvasStream = canvas.captureStream(frameRate);

        // Gemischten Audio Stream hinzufügen
        if (mixedAudioStream) {
            mixedAudioStream.getAudioTracks().forEach(track => canvasStream.addTrack(track));
        }

        return {
            combinedStream: canvasStream,
            canvas: {
                element: canvas,
                stream: canvasStream,
                videos: [mainVideo, overlayVideo]
            }
        };
    }

    static async getAudioStreams(audioDevices) {
        if (!audioDevices || audioDevices.length === 0) return [];

        const audioStreams = await Promise.all(
            audioDevices.map(async device => {
                try {
                    const deviceId = typeof device === 'string' ? device : device.deviceId;
                    const audioConstraints = typeof device === 'string' ? {} : device;

                    return await navigator.mediaDevices.getUserMedia(this.prepareAudioConstraints(deviceId, audioConstraints));
                } catch (error) {
                    console.warn(`Audio device with ID ${deviceId} konnte nicht abgerufen werden.`, error);
                    return null;
                }
            })
        );

        return audioStreams.filter(stream => stream !== null);
    }

    static combineStreams(videoStream, audioStream) {
        const combinedStream = new MediaStream();
        if (videoStream) {
            videoStream.getVideoTracks().forEach(track => combinedStream.addTrack(track));
            // Entferne Audio-Tracks vom VideoStream, wenn vorhanden
            videoStream.getAudioTracks().forEach(track => track.stop());
        }
        if (audioStream) {
            audioStream.getAudioTracks().forEach(track => combinedStream.addTrack(track));
        }
        return combinedStream;
    }

    static mixAudioStreams(audioStreams) {
        if (!audioStreams || audioStreams.length === 0) return { stream: null, audioContext: null };

        const audioContext = new (window.AudioContext || window.webkitAudioContext)();
        const destination = audioContext.createMediaStreamDestination();

        audioStreams.forEach(stream => {
            const source = audioContext.createMediaStreamSource(stream);
            source.connect(destination);
        });

        return { stream: destination.stream, audioContext };
    }

    static generateUniqueId() {
        return `${new Date().getTime()}`;
    }

    static async saveVideoData(chunks, callback, id, options) {
        const { screen, camera, audio, systemAudio, combined } = chunks;

        const createBlobData = async (chunks, contentType) => {
            if (!chunks || chunks.length === 0) return null;
            const blob = new Blob(chunks, { type: contentType });
            const arrayBuffer = await blob.arrayBuffer();
            return {
                bytes: new Uint8Array(arrayBuffer),
                blobUrl: URL.createObjectURL(blob),
                contentType
            };
        };

        const result = {
            captureData: await createBlobData(screen, options.contentType),
            cameraData: await createBlobData(camera, options.contentType),
            audioData: await createBlobData(audio, options.audioContentType || 'audio/webm'),
            systemAudioData: await createBlobData(systemAudio, options.audioContentType || 'audio/webm'),
            combinedData: await createBlobData(combined, options.contentType),
            options: options,
            captureId: id
        };

        if (callback['invokeMethodAsync']) {
            callback.invokeMethodAsync('Invoke', result);
        }
    }

    // Neue Hilfsmethoden zum Erfassen eines Fotos:

    static captureImageFromCanvas(canvas, contentType) {
        return new Promise(resolve => {
            canvas.toBlob(blob => {
                if (blob) {
                    blob.arrayBuffer().then(buffer => {
                        resolve({
                            bytes: new Uint8Array(buffer),
                            blobUrl: URL.createObjectURL(blob),
                            contentType
                        });
                    });
                } else {
                    resolve(null);
                }
            }, contentType);
        });
    }

    static async captureImageFromVideo(video, contentType) {
        const canvas = document.createElement('canvas');
        canvas.width = video.videoWidth || 640;
        canvas.height = video.videoHeight || 480;
        const ctx = canvas.getContext('2d');
        ctx.drawImage(video, 0, 0, canvas.width, canvas.height);
        return await this.captureImageFromCanvas(canvas, contentType);
    }

    static async captureImageFromStream(stream, contentType) {
        return new Promise(resolve => {
            const video = document.createElement('video');
            video.srcObject = stream;
            video.muted = true;
            video.play();
            video.addEventListener('loadedmetadata', async () => {
                const result = await this.captureImageFromVideo(video, contentType);
                resolve(result);
            });
        });
    }

    static async getDevices() {
        return await navigator.mediaDevices.enumerateDevices();
    }

    static async getAvailableAudioDevices() {
        try {
            await navigator.mediaDevices.getUserMedia({ video: false, audio: true });
        } catch (e) { }
        const devices = await navigator.mediaDevices.enumerateDevices();
        return devices.filter(device => device.kind === 'audioinput');
    }

    static async getAvailableVideoDevices() {
        try {
            await navigator.mediaDevices.getUserMedia({ video: true, audio: false });
        } catch (e) { }
        const devices = await navigator.mediaDevices.enumerateDevices();
        return devices.filter(device => device.kind === 'videoinput');
    }
}

window.MudExCapture = MudExCapture;

class MudExColorHelper {

    static ensureHex(v) {
        try {
            if (!this.isHex(v) && v.toLowerCase().startsWith('rgb')) {
                v = this.rgbaToHex(v);
            }
            return v;
        }
        catch (e) {
            return v;
        }
    }
    
    static isHex(h) {
        if (!h) {
            return false;
        } 
        h = h.replace('#', '');
        var a = parseInt(h, 16);
        return (a.toString(16) === h);
    }
    
    static hexToRgbA(hex) {
        try {
            var c;
            if (/^#([A-Fa-f0-9]{3}){1,2}$/.test(hex)) {
                c = hex.substring(1).split('');
                if (c.length == 3) {
                    c = [c[0], c[0], c[1], c[1], c[2], c[2]];
                }
                c = '0x' + c.join('');
                return 'rgba(' + [(c >> 16) & 255, (c >> 8) & 255, c & 255].join(',') + ',1)';
            }
        }
        catch (error) {
            return '';
        }
        return '';
    }
    
    static rgbaToHex(orig) {
        try {
            var a, isPercent, rgb = orig.replace(/\s/g, '').match(/^rgba?\((\d+),(\d+),(\d+),?([^,\s)]+)?/i), alpha = (rgb && rgb[4] || "").trim(), hex = rgb ?
                (rgb[1] | 1 << 8).toString(16).slice(1) +
                (rgb[2] | 1 << 8).toString(16).slice(1) +
                (rgb[3] | 1 << 8).toString(16).slice(1) : orig;
            if (alpha !== "") {
                a = alpha;
            }
            else {
                //a = 01;
                a = 0x1;
            }
            a = ((a * 255) | 1 << 8).toString(16).slice(1);
            hex = hex + a;
            return hex;
        }
        catch (error) {
            return '';
        }
    }
    
    static isTransparent(v) {
        return v && (v.toLowerCase() === 'transparent' || v.includes('NaN'));
    }
    
    static isNone(v) {
        return v && (v.toLowerCase() === 'none' || v.includes('ed'));
    }
    
    static isTransparentOrNone(v) {
        return this.isNone(v) || this.isTransparent(v);
    }
    
    static argbToHex (color) {
        return '#' + ('000000' + (color & 0xFFFFFF).toString(16)).slice(-6);
    }

    static hexToArgb (hexColor) {
        return parseInt(hexColor.replace('#', 'FF'), 16) << 32;
    }

    static hexToHsl(hex) {
        return this.rgbToHsl(this.hexToRgb(hex));
    }

    static hslToHex(hsl) {
        return this.rgbToHex(this.hslToRgb(hsl));
    }

    static setLuminance (hex, luminance) {
        if (!hex) {
            return hex;
        }
        var hsl = this.rgbToHsl(this.hexToRgb(hex));
        hsl.l = Math.max(Math.min(1, luminance), 0);
        return this.rgbToHex(this.hslToRgb(hsl));
    }

    static hexToRgb (hex) {
        const result = /^#?([a-f\d]{2})([a-f\d]{2})([a-f\d]{2})$/i.exec(hex);

        return result ? {
            r: parseInt(result[1], 16),
            g: parseInt(result[2], 16),
            b: parseInt(result[3], 16)
        } : null;
    }

    static rgbIntToHex (rgb) {
        let hex = Number(rgb).toString(16);

        if (hex.length < 6) {
            hex = '000000'.substring(hex.length) + hex;
        }
        return hex;
    }

    static hslToRgb (hsl) {
        const h = hsl.h,
            s = hsl.s,
            l = hsl.l;
        let hue2rgb,
            r,
            g,
            b,
            p,
            q;

        if (s === 0) {
            r = g = b = l;
        } else {
            hue2rgb = function (p, q, t) {
                if (t < 0) {
                    t += 1;
                }
                if (t > 1) {
                    t -= 1;
                }
                if (t < 1 / 6) {
                    return p + (q - p) * 6 * t;
                }
                if (t < 1 / 2) {
                    return q;
                }
                if (t < 2 / 3) {
                    return p + (q - p) * (2 / 3 - t) * 6;
                }
                return p;
            };

            q = l < 0.5 ? l * (1 + s) : l + s - l * s;
            p = 2 * l - q;
            r = hue2rgb(p, q, h + 1 / 3);
            g = hue2rgb(p, q, h);
            b = hue2rgb(p, q, h - 1 / 3);
        }

        return {
            r: MudExNumber.constrain(Math.round(r * 255), 0, 255),
            g: MudExNumber.constrain(Math.round(g * 255), 0, 255),
            b: MudExNumber.constrain(Math.round(b * 255), 0, 255)
        };
    }

    static rgbToHsl (rgb) {
        if (!rgb) {
            return rgb;
        }

        const r = rgb.r / 255,
            g = rgb.g / 255,
            b = rgb.b / 255,
            max = Math.max(r, g, b),
            min = Math.min(r, g, b),
            l = (max + min) / 2;
        let h,
            s,
            d;

        if (max === min) {
            h = s = 0;
        } else {
            d = max - min;
            s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
            switch (max) {
            case r:
                h = (g - b) / d + (g < b ? 6 : 0);
                break;
            case g:
                h = (b - r) / d + 2;
                break;
            case b:
                h = (r - g) / d + 4;
                break;
            }
            h /= 6;
        }

        return { h: h, s: s, l: l };
    }

    static rgbToHex (rgb) {
        const tohex = function (value) {
            const hex = value.toString(16);

            return hex.length === 1 ? '0' + hex : hex;
        };

        return '#' + tohex(rgb.r) + tohex(rgb.g) + tohex(rgb.b);
    }

    static getOptimalForegroundColor (backgroundColor, lightforegroundResult, darkforegroundResult) {
        if (this.perceivedBrightness(backgroundColor) > 190) {
            return darkforegroundResult || '#000000';
        }
        return lightforegroundResult || '#FFFFFF';
    }

    static perceivedBrightness (color) {
        if (!color) {
            return 0;
        }
        if (typeof color !== 'object') {
            color = this.hexToRgb(color);
        }
        return Math.sqrt(color.r * color.r * 0.241 + color.g * color.g * 0.691 + color.b * color.b * 0.068);
    }
    
}
window.MudExColorHelper = MudExColorHelper;
class MudExCssHelper {
    static getCssVariables() {
        // Get CSS variables from stylesheets
        const sheetVariables = Array.from(document.styleSheets)
            .filter(sheet => sheet.href === null || sheet.href.startsWith(window.location.origin))
            .reduce((acc, sheet) => (acc = [...acc, ...Array.from(sheet.cssRules).reduce((def, rule) => (def = rule.selectorText === ":root"
                ? [...def, ...Array.from(rule.style).filter(name => name.startsWith("--"))]
                : def), [])]), []);

        // Get CSS variables from inline styles
        const inlineStyles = document.documentElement.style;
        const inlineVariables = Array.from(inlineStyles).filter(name => name.startsWith("--"));

        // Combine and remove duplicates
        const allVariables = Array.from(new Set([...sheetVariables, ...inlineVariables]));

        return allVariables.map(name => ({ key: name, value: this.getCssVariableValue(name) }));
    }
    
    static findCssVariables(value) {
        value = value.toLowerCase();
        const helper = MudExColorHelper;//window[window['___appJsNameSpace']]['ColorHelper'];
        return this.getCssVariables().filter(v => v.value.toLowerCase().includes(value) || helper.ensureHex(v.value).includes(helper.ensureHex(value)));
    }
    
    static getCssVariableValue(varName) {
        if (!varName.startsWith('--')) {
            varName = '--' + varName;
        }
        return getComputedStyle(document.documentElement).getPropertyValue(varName).trim();
    }
    
    static setCssVariableValue(varName, value) {
        if (!varName.startsWith('--')) {
            varName = '--' + varName;
        }
        document.documentElement.style.setProperty(varName, value);
    }

    static setElementAppearance(selector, className, style, keepExisting) {
        var element = document.querySelector(selector);
        this.setElementAppearanceOnElement(element, className, style, keepExisting);

    }

    static setElementAppearanceOnElement(element, className, style, keepExisting) {
        if (element) {      
            element.className = keepExisting && element.className ? element.className + ' ' + className : className;
            element.style.cssText = keepExisting && element.style.cssText ? element.style.cssText + ' ' + style : style;
        }
    }

    static removeElementAppearance(selector, className, style) {
        var element = document.querySelector(selector);
        this.removeElementAppearanceOnElement(element, className, style);
    }

    static removeElementAppearanceOnElement(element, className, style) {
        if (element) {
            if (className) {
                element.classList.remove(className);
            }
            if (style) {
                let styles = element.style.cssText.split(';')
                    .map(s => s.trim())
                    .filter(s => s !== style && !s.startsWith(style.split(':')[0]))
                    .join('; ');
                element.style.cssText = styles;
            }
        }
    }

    static createTemporaryClass(style, className) {
        className = className || 'class_' + Math.random().toString(36).substr(2, 9);

        // Remove leading dot if exists
        className = className.startsWith('.') ? className.slice(1) : className;

        let styleElement = document.getElementById('mud-ex-dynamic-styles');

        if (!styleElement) {
            styleElement = document.createElement('style');
            styleElement.type = 'text/css';
            styleElement.id = 'mud-ex-dynamic-styles';
            document.head.appendChild(styleElement);
        }

        styleElement.sheet.insertRule('.' + className + ' { ' + style + ' }', 0);

        return className;
    }

    /**
     * Positions a popup element (popupId) at the bottom-left of an anchor element (anchorId)
     * using position:fixed so it escapes any ancestor's overflow / clipping.
     * Flips upward when there isn't enough room below, clamps to viewport horizontally.
     */
    static floatPopupAtAnchor(anchorId, popupId) {
        const anchor = document.getElementById(anchorId);
        const popup = document.getElementById(popupId);
        if (!anchor || !popup) return;

        // Reset to natural size so offsetHeight/Width are accurate
        popup.style.maxWidth = '';
        const rect = anchor.getBoundingClientRect();
        const viewportH = window.innerHeight || document.documentElement.clientHeight;
        const viewportW = window.innerWidth || document.documentElement.clientWidth;
        const margin = 8;

        popup.style.position = 'fixed';

        // Make sure popup is at least as wide as the anchor
        const minWidth = Math.max(rect.width, popup.offsetWidth || 0);
        popup.style.minWidth = minWidth + 'px';

        // Cap height to remaining vertical space if needed
        const spaceBelow = viewportH - rect.bottom - margin;
        const spaceAbove = rect.top - margin;
        const popupH = popup.offsetHeight;

        let openUpward = false;
        if (popupH > spaceBelow && spaceAbove > spaceBelow) openUpward = true;

        if (openUpward) {
            const maxH = Math.max(120, spaceAbove);
            popup.style.maxHeight = maxH + 'px';
            popup.style.top = Math.max(margin, rect.top - 2 - Math.min(popupH, maxH)) + 'px';
        } else {
            const maxH = Math.max(120, spaceBelow);
            popup.style.maxHeight = maxH + 'px';
            popup.style.top = (rect.bottom + 2) + 'px';
        }

        // Horizontal: clamp so the popup stays in the viewport
        let left = rect.left;
        const popupW = popup.offsetWidth;
        if (left + popupW > viewportW - margin) left = Math.max(margin, viewportW - popupW - margin);
        if (left < margin) left = margin;
        popup.style.left = left + 'px';
        popup.style.right = 'auto';
    }

    static deleteClassRule(className) {
        let styleElement = document.getElementById('mud-ex-dynamic-styles');
        if (!styleElement) {
            return;
        }
        let styleSheet = styleElement.sheet;
        var rules = styleSheet.cssRules || styleSheet.rules;

        // Remove leading dot if exists
        className = className.startsWith('.') ? className.slice(1) : className;

        for (var i = 0; i < rules.length; i++) {
            if (rules[i].selectorText === '.' + className) {
                if (styleSheet.deleteRule) {
                    styleSheet.deleteRule(i);
                } else if (styleSheet.removeRule) {
                    styleSheet.removeRule(i);
                }
                break;
            }
        }
    }

    /**
     * Returns all available CSS class names declared in loaded stylesheets.
     * Result groups class names by their source (stylesheet href / 'inline').
     * Cross-origin stylesheets are silently skipped (CORS would throw on cssRules access).
     */
    static getAllCssClasses(options) {
        options = options || {};
        const includeStyles = options.includeStyles !== false;
        const prefix = (options.prefix || '').toString();
        const sourceFilter = (options.sourceFilter || '').toString().toLowerCase();
        const classRegex = /\.([a-zA-Z_][\w-]*)/g;
        const groups = new Map();
        const collected = new Map();

        const sourceLabel = sheet => {
            if (!sheet) return 'inline';
            if (sheet.href) {
                try {
                    const u = new URL(sheet.href, window.location.href);
                    return (u.pathname || sheet.href).split('/').pop() || sheet.href;
                } catch { return sheet.href; }
            }
            return sheet.ownerNode && sheet.ownerNode.id ? '#' + sheet.ownerNode.id : 'inline';
        };

        const handleRule = (rule, source) => {
            if (!rule) return;
            // CSSGroupingRule (media, supports, layer, ...) -> recurse
            if (rule.cssRules && rule.cssRules.length && !rule.selectorText) {
                Array.from(rule.cssRules).forEach(r => handleRule(r, source));
                return;
            }
            const sel = rule.selectorText;
            if (!sel) return;
            let m;
            classRegex.lastIndex = 0;
            while ((m = classRegex.exec(sel)) !== null) {
                const cls = m[1];
                if (prefix && !cls.startsWith(prefix)) continue;
                const key = cls;
                let entry = collected.get(key);
                if (!entry) {
                    entry = { name: cls, selectors: [], source: source, styles: '' };
                    collected.set(key, entry);
                }
                if (entry.selectors.indexOf(sel) === -1) entry.selectors.push(sel);
                if (includeStyles && rule.style && rule.style.cssText && !entry.styles) {
                    entry.styles = rule.style.cssText.trim();
                }
            }
        };

        Array.from(document.styleSheets).forEach(sheet => {
            const src = sourceLabel(sheet);
            if (sourceFilter && src.toLowerCase().indexOf(sourceFilter) === -1) return;
            let rules;
            try { rules = sheet.cssRules; } catch { return; }
            if (!rules) return;
            Array.from(rules).forEach(rule => handleRule(rule, src));
        });

        collected.forEach(entry => {
            const list = groups.get(entry.source) || [];
            list.push(entry);
            groups.set(entry.source, list);
        });

        const result = [];
        groups.forEach((items, source) => {
            items.sort((a, b) => a.name.localeCompare(b.name));
            result.push({ source: source, classes: items });
        });
        result.sort((a, b) => a.source.localeCompare(b.source));
        return result;
    }

    /**
     * Returns the inline cssText for the first rule whose selector matches `.className`
     * exactly or starts with `.className` followed by a non-class boundary character.
     */
    static getClassStyles(className) {
        if (!className) return '';
        if (className.startsWith('.')) className = className.slice(1);
        const dotted = '.' + className;
        const sheets = Array.from(document.styleSheets);
        const result = [];
        const visit = rule => {
            if (!rule) return;
            if (rule.cssRules && !rule.selectorText) {
                Array.from(rule.cssRules).forEach(visit);
                return;
            }
            if (!rule.selectorText) return;
            const selectors = rule.selectorText.split(',').map(s => s.trim());
            for (const s of selectors) {
                if (s === dotted) {
                    if (rule.style && rule.style.cssText) result.push(rule.style.cssText.trim());
                    return;
                }
            }
        };
        for (const sheet of sheets) {
            let rules;
            try { rules = sheet.cssRules; } catch { continue; }
            if (!rules) continue;
            Array.from(rules).forEach(visit);
        }
        return result.join(' ');
    }

    /**
     * Returns the computed style cssText of the first element matching the selector.
     * Useful for previewing what a combined class string actually resolves to.
     */
    static getComputedStyleFor(selector, propertyList) {
        const el = document.querySelector(selector);
        if (!el) return '';
        const cs = window.getComputedStyle(el);
        if (propertyList && propertyList.length) {
            return propertyList.map(p => `${p}: ${cs.getPropertyValue(p)}`).join('; ');
        }
        const out = [];
        for (let i = 0; i < cs.length; i++) {
            const p = cs[i];
            out.push(`${p}: ${cs.getPropertyValue(p)}`);
        }
        return out.join('; ');
    }
}
window.MudExCssHelper = MudExCssHelper;
class MudExDomHelper {
    dom;
    
    constructor(dom) {
        this.dom = dom;
    }

    _asArray(val) {
        return Array.isArray(val) ? val : [val];
    }

    down(q) {
        var d = this.dom.querySelector(q);
        return d ? new MudExDomHelper(d) : null;
    }

    isVisible(deep) {
        if (!deep) {
            return this.dom.style.display !== 'none' && this.dom.style.visibility !== 'hidden';
        }
        var element = this.dom;
        if (element.offsetWidth === 0 || element.offsetHeight === 0) return false;
        var height = document.documentElement.clientHeight,
            rects = element.getClientRects(),
            onTop = function (r) {
                var x = (r.left + r.right) / 2, y = (r.top + r.bottom) / 2;
                return document.elementFromPoint(x, y) === element;
            };
        for (var i = 0, l = rects.length; i < l; i++) {
            var r = rects[i],
                inViewport = r.top > 0 ? r.top <= height : (r.bottom > 0 && r.bottom <= height);
            if (inViewport && onTop(r)) return true;
        }
        return false;
    }

    setStyle(styles) {
        Object.assign(this.dom.style, styles);
        return this;
    }
    
    getStyleValue(name) {
        return this.dom.style.getPropertyValue(name);
    }

    addCls(names) {
        this._asArray(names).forEach((css) => this.dom.classList.add(css));
        return this;
    }

    removeCls(names) {
        this._asArray(names).forEach((css) => this.dom.classList.remove(css));
        return this;
    }

    toggleCls(names) {
        this._asArray(names).forEach((css) => {
            if (this.dom.classList.contains(css)) {
                this.removeCls(css);
            } else {
                this.addCls(css);
            }
        });
        return this;
    }

    show() {
        this.dom.style.display = '';
        return this;
    }

    hide(animate) {
        this.dom.style.display = 'none';
        return this;
    }

    getBounds() { return this.dom.getBoundingClientRect(); }
    getWidth() { return this.getBounds().width; }
    getHeight() { return this.getBounds().height; }
    getX() { return this.getXY()[0]; }
    getY() { return this.getXY()[1]; }
    getXY() {
        var round = Math.round,
            body = document.body,
            dom = this.dom,
            x = 0,
            y = 0,
            bodyRect, rect;

        if (dom !== document && dom !== body) {
            // IE (including IE10) throws an error when getBoundingClientRect
            // is called on an element not attached to dom
            try {
                bodyRect = body.getBoundingClientRect();
                rect = dom.getBoundingClientRect();

                x = rect.left - bodyRect.left;
                y = rect.top - bodyRect.top;
            }
            catch (ex) {
                // This block is intentionally left blank
            }
        }
        return [round(x), round(y)];
    }

    forcefocus() {
        this.dom.focus({ focusVisible: true });        
    }

    focusDelayed(delay) {
        this.forcefocus();
        setTimeout(() => this.forcefocus(), delay || 50);        
        return this;
    }
    
    static focusElementDelayed(selectorOrElement, delay, eventToStop) {
        let result = this.create(selectorOrElement);
        if (eventToStop) {
            eventToStop.stopPropagation();
            eventToStop.preventDefault();
        }
        return result ? result.focusDelayed(delay) : null;
    }

    /** The scrollable ancestor of an element, the document excluded. */
    static scrollParent(element) {
        for (let parent = element?.parentElement; parent && parent !== document.body; parent = parent.parentElement) {
            const overflow = getComputedStyle(parent).overflowY;
            if (/(auto|scroll|overlay)/.test(overflow) && parent.scrollHeight > parent.clientHeight) {
                return parent;
            }
        }
        return null;
    }

    /**
     * Brings an element into view INSIDE its own scroll container. scrollIntoView walks every scrollable
     * ancestor including the document, so an element in a popover - rendered far outside the viewport until
     * it is positioned - drags the whole page along. Without a scrollable container this does nothing.
     */
    static scrollIntoContainer(selectorOrElement, center = true) {
        const element = MudExDomHelper.ensureElement(selectorOrElement);
        const container = MudExDomHelper.scrollParent(element);
        if (!element || !container) {
            return false;
        }

        const offset = element.getBoundingClientRect().top - container.getBoundingClientRect().top + container.scrollTop;
        container.scrollTop = center
            ? offset - Math.max(0, (container.clientHeight - element.offsetHeight) / 2)
            : offset;
        return true;
    }

    static ensureElement(selectorOrElement) {
        return typeof selectorOrElement === 'string' ?
            document.querySelector(selectorOrElement) : selectorOrElement;
    }

    static create(selectorOrElement) {
        let el = this.ensureElement(selectorOrElement);
        return el ? new MudExDomHelper(el) : null;
    }

    static toRelative(element, useWindowAsReference = false) {

        if (!element || !(element instanceof HTMLElement)) {
            console.error("Das angegebene Element ist ungültig.");
            return;
        }

        const parent = element.offsetParent;
        const referenceWidth = useWindowAsReference || !parent ? window.innerWidth : parent.offsetWidth;
        const referenceHeight = useWindowAsReference || !parent ? window.innerHeight : parent.offsetHeight;

        if (!referenceWidth || !referenceHeight) {
            console.warn("No reference to set relatives");
            return;
        }

        const computedStyle = getComputedStyle(element);
        const leftPx = parseFloat(computedStyle.left);
        const topPx = parseFloat(computedStyle.top);
        const widthPx = parseFloat(computedStyle.width);
        const heightPx = parseFloat(computedStyle.height);

        const leftPercent = (leftPx / referenceWidth) * 100;
        const topPercent = (topPx / referenceHeight) * 100;
        const widthPercent = (widthPx / referenceWidth) * 100;
        const heightPercent = (heightPx / referenceHeight) * 100;

        element.style.left = `${leftPercent}%`;
        element.style.top = `${topPercent}%`;
        
        if (element.style.width && element.style.width !== 'auto') {
            element.style.width = `${widthPercent}%`;
        }
        if (element.style.height && element.style.height !== 'auto') {
            element.style.height = `${heightPercent}%`;
        }

    }

    static toAbsolute(element, sizesAuto) {
        element.style.position = 'absolute';
        var rect = element.getBoundingClientRect();
        element.style.left = rect.left + "px";
        element.style.top = rect.top + "px";

        if (sizesAuto) {
            element.style.width = 'auto';
           // element.style.height = 'auto';
        } else {
            element.style.width = rect.width + "px";
           // element.style.height = rect.height + "px";
        }
    }

    static ensureElementIsInScreenBounds(element) {
        var rect = element.getBoundingClientRect();
        var rectIsEmpty = rect.width === 0 && rect.height === 0;
        if (rectIsEmpty) {
            const ro = new ResizeObserver(entries => {
                ro.disconnect();
                this.ensureElementIsInScreenBounds(element);
            });

            ro.observe(element);
            return;
        }

        var animationIsRunning = !!element.getAnimations().length;
        if (animationIsRunning) {
            element.addEventListener('animationend', (e) => this.ensureElementIsInScreenBounds(element), { once: true });
            return;
        }
        if (rect.left < 0) {
            element.style.left = '0px';
        }
        if (rect.top < 0) {
            element.style.top = '0px';
        }
        if (rect.right > window.innerWidth) {
            element.style.left = (window.innerWidth - element.offsetWidth) + 'px';
        }
        if (rect.bottom > window.innerHeight) {
            element.style.top = (window.innerHeight - element.offsetHeight) + 'px';
        }
    }

    static syncSize(main, target, options, callbackRef) {
        options = options || { width: true, height: false, live: true, minWidth: 'auto' };
        var mainEl = MudExObserver.getElement(main);
        var sourceEl = MudExObserver.getElement(target);
        mainEl = mainEl?.parentElement || mainEl;

        if (!mainEl || !sourceEl) return;

        var sourceRect = sourceEl.getBoundingClientRect();
        //var computedStyle = window.getComputedStyle(sourceEl);
        //var initialWidth = computedStyle.width;
        //var initialHeight = computedStyle.height;
        var initialWidth = sourceRect.width + 'px';
        var initialHeight = sourceRect.height + 'px';

        if (options.minWidth === 'auto') {
            options.minWidth = initialWidth;
        }
        if (options.minHeight === 'auto') {
            options.minHeight = initialHeight;
        }

        function updateSize() {
            var rect = mainEl.getBoundingClientRect();
            if (options.width) {
                var width = rect.width;
                sourceEl.style.width = width + 'px';
                if (options.minWidth) {
                    sourceEl.style.minWidth = options.minWidth;
                }
            }
            if (options.height) {
                var height = rect.height;
                sourceEl.style.height = height + 'px';
                if (options.minHeight) {
                    sourceEl.style.minHeight = options.minHeight;
                }
            }
            if (callbackRef) {
                callbackRef.invokeMethodAsync('OnSyncResized', rect, null, null); // TODO: pass mainEl and sourceEl
            }
        }

        updateSize();

        if (options.live) {
            var resizeObserver = new ResizeObserver(() => {
                if (!mainEl.isConnected) {
                    resizeObserver.disconnect();
                    return;
                }
                updateSize();
            });
            resizeObserver.observe(mainEl);
        }
    }

    
}

window.MudExDomHelper = MudExDomHelper;
class MudExEventHelper {
    static isWithin(event, element) {
        if (!element || !event) {
            return false;
        }
        let rect = element.getBoundingClientRect();
        return (event.clientX > rect.left &&
        event.clientX < rect.right &&
        event.clientY < rect.bottom &&
        event.clientY > rect.top);
    }

    static clickElementById(elementId) {
        var retries = 5;
        function tryClick() {
            var elem = document.querySelector('#' + elementId) || document.getElementById(elementId);
            if (elem) {
                elem.click();
            } else if (retries > 0) {
                retries--;
                setTimeout(tryClick, 100);  // try again after 100ms
            }
        }
        tryClick();
    }

    static stringifyEvent(e) {
        const obj = {};
        for (let k in e) {
            obj[k] = e[k];
        }
        return JSON.stringify(obj, (k, v) => {
            if (v instanceof Node)
                return 'Node';
            if (v instanceof Window)
                return 'Window';
            return v;
        }, ' ');
    }

    static stopFor(e, element, milliseconds) {
        if (e === undefined || e === null)
            return;
        e.__internalDispatched = true;
        e.preventDefault();
        e.stopPropagation();
        e.stopImmediatePropagation();
        if (milliseconds) {
            setTimeout(() => {
                //const newEvent = new MouseEvent('click', {
                //    bubbles: true,
                //    cancelable: true,
                //    view: window
                //});

                element.dispatchEvent(e);
            }, milliseconds);
        }
    }

    static cloneEvent(e, serializable) {
        if (serializable) {
            return JSON.parse(this.stringifyEvent(event));
        }
        if (e === undefined || e === null)
            return undefined;
        function ClonedEvent() { }
        ;
        let clone = new ClonedEvent();
        for (let p in e) {
            let d = Object.getOwnPropertyDescriptor(e, p);
            if (d && (d.get || d.set))
                Object.defineProperty(clone, p, d);
            else
                clone[p] = e[p];
        }
        Object.setPrototypeOf(clone, e);
        return clone;
    }

    static addEventListenerCallback(element, eventName, methodName, dotnet) {

        var callback = (event) => {
            const eventData = {
                type: event.type,
                targetId: event.target.id,
                clientX: event.clientX,
                clientY: event.clientY
            };

            dotnet.invokeMethodAsync(methodName, eventData);
        };

        if (element === undefined || element === null)
            return;
        if (element.addEventListener) {
            element.addEventListener(eventName, callback);
        } else {
            element.attachEvent('on' + eventName, callback);
        }
    }
}

window.MudExEventHelper = MudExEventHelper;
/**
 * External file drops for any component that renders drop targets.
 *
 * Blazor's DragEventArgs only carries file names, never the files, so the only way to turn a drop from the
 * operating system into an IBrowserFile is to put the dropped files on a real file input and dispatch its
 * change event. That is what this does, and it is the same trick MudExUploadEdit uses.
 *
 * The listeners sit on the document in the capture phase, so they run before the target's own Blazor drop
 * handler and can claim the event. Targets are found by their data attributes, so no element reference per
 * target is needed - which is what lets one zone serve any number of them.
 */
window.MudExExternalFileDrop = {
    attach: function (zoneId, inputElement, dotnet) {
        const selector = '[data-mudex-drop-zone="' + zoneId + '"][data-mudex-drop-target]';

        function targetKey(e) {
            const el = e.target instanceof Element ? e.target.closest(selector) : null;
            return el ? el.getAttribute('data-mudex-drop-target') : null;
        }

        function hasFiles(e) {
            return !!e.dataTransfer && Array.from(e.dataTransfer.types || []).indexOf('Files') >= 0;
        }

        function onDragOver(e) {
            if (!hasFiles(e) || targetKey(e) === null) {
                return;
            }
            e.preventDefault();
        }

        async function onDrop(e) {
            if (!hasFiles(e)) {
                return;
            }
            const key = targetKey(e);
            if (key === null) {
                return;
            }

            e.preventDefault();
            e.stopPropagation();

            // Tell .NET which target was hit before the change event fires, otherwise the files arrive
            // without one.
            await dotnet.invokeMethodAsync('SetExternalDropTargetKey', key);

            const container = new DataTransfer();
            Array.from(e.dataTransfer.files).forEach(f => container.items.add(f));
            inputElement.files = container.files;
            inputElement.dispatchEvent(new Event('change', { bubbles: true }));
        }

        document.addEventListener('dragover', onDragOver, true);
        document.addEventListener('drop', onDrop, true);

        return {
            dispose: () => {
                document.removeEventListener('dragover', onDragOver, true);
                document.removeEventListener('drop', onDrop, true);
            }
        };
    }
};

/**
 * Rubber band selection and drag auto scrolling for MudExFileGrid.
 *
 * Pointer moves happen per frame, so drawing the rectangle, hit testing and the scrolling stay in the
 * browser - going through interop for every move would make the drag stutter. .NET only hears the result:
 * the keys of the entries the rectangle touched, once, when the drag ends.
 */
window.MudExFileGridSelection = {
    attach: function (container, dotnet, rubberBand) {
        if (!container) {
            return null;
        }

        const EDGE = 48;
        const SPEED = 18;
        let autoY = null;
        let frame = null;

        function scroller() {
            return container.querySelector('.mud-ex-file-grid-scroll') || container;
        }

        function step() {
            frame = null;
            if (autoY === null) {
                return;
            }

            const element = scroller();
            const box = element.getBoundingClientRect();
            const fromTop = autoY - box.top;
            const fromBottom = box.bottom - autoY;

            // The closer to the edge, the faster - the same feel as a file explorer.
            if (fromTop < EDGE) {
                element.scrollTop -= SPEED * (1 - Math.max(fromTop, 0) / EDGE);
            } else if (fromBottom < EDGE) {
                element.scrollTop += SPEED * (1 - Math.max(fromBottom, 0) / EDGE);
            }

            frame = requestAnimationFrame(step);
        }

        function autoScroll(y) {
            autoY = y;
            if (frame === null) {
                frame = requestAnimationFrame(step);
            }
        }

        function stopAutoScroll() {
            autoY = null;
            if (frame !== null) {
                cancelAnimationFrame(frame);
                frame = null;
            }
        }

        function onDragOver(e) {
            autoScroll(e.clientY);
        }

        function onDragLeave(e) {
            // Fires between children too, so only a target outside the grid ends the scrolling.
            if (!container.contains(e.relatedTarget)) {
                stopAutoScroll();
            }
        }

        container.addEventListener('dragover', onDragOver);
        container.addEventListener('dragleave', onDragLeave);
        document.addEventListener('dragend', stopAutoScroll);
        document.addEventListener('drop', stopAutoScroll);

        let band = null;
        let startX = 0;
        let startY = 0;
        let additive = false;
        let started = false;
        let hit = [];

        // Below this a drag is a click, and a band flashing up on every click looks broken.
        const THRESHOLD = 4;

        function itemRects() {
            return Array.from(container.querySelectorAll('[data-file-grid-key]')).map(el => ({
                key: el.getAttribute('data-file-grid-key'),
                element: el,
                rect: el.getBoundingClientRect()
            }));
        }

        function intersects(a, b) {
            return a.left < b.right && a.right > b.left && a.top < b.bottom && a.bottom > b.top;
        }

        function bandRect() {
            const box = band.getBoundingClientRect();
            return { left: box.left, top: box.top, right: box.right, bottom: box.bottom };
        }

        function onPointerDown(e) {
            // Only a drag that starts on the free space is a rubber band - one that starts on an entry is a
            // drag of that entry.
            if (e.button !== 0 || (e.target instanceof Element && e.target.closest('[data-file-grid-key]'))) {
                return;
            }

            additive = e.ctrlKey || e.metaKey || e.shiftKey;
            startX = e.clientX;
            startY = e.clientY;

            band = document.createElement('div');
            band.className = 'mud-ex-file-grid-band';
            band.style.position = 'fixed';
            band.style.left = startX + 'px';
            band.style.top = startY + 'px';
            band.style.width = '0';
            band.style.height = '0';
            band.style.pointerEvents = 'none';
            band.style.zIndex = '10';
            band.style.visibility = 'hidden';
            document.body.appendChild(band);

            started = false;
            hit = [];
            container.setPointerCapture?.(e.pointerId);
            window.addEventListener('pointermove', onPointerMove);
            window.addEventListener('pointerup', onPointerUp);
            window.addEventListener('pointercancel', cancel);
            window.addEventListener('keydown', onKeyDown);
        }

        function markTouched() {
            const box = bandRect();
            hit = [];
            for (const item of itemRects()) {
                const touched = intersects(box, item.rect);
                if (touched) {
                    hit.push(item.key);
                }
                item.element.classList.toggle('mud-ex-file-grid-band-hit', touched);
            }
        }

        function clearMarks() {
            for (const element of container.querySelectorAll('.mud-ex-file-grid-band-hit')) {
                element.classList.remove('mud-ex-file-grid-band-hit');
            }
        }

        function onPointerMove(e) {
            if (!band) {
                return;
            }

            if (!started && Math.abs(e.clientX - startX) < THRESHOLD && Math.abs(e.clientY - startY) < THRESHOLD) {
                return;
            }

            // Showing the band only once the pointer really moved keeps a plain click quiet.
            started = true;
            band.style.visibility = 'visible';
            autoScroll(e.clientY);
            band.style.left = Math.min(startX, e.clientX) + 'px';
            band.style.top = Math.min(startY, e.clientY) + 'px';
            band.style.width = Math.abs(e.clientX - startX) + 'px';
            band.style.height = Math.abs(e.clientY - startY) + 'px';

            // The user sees what the rectangle covers while dragging, the way a file explorer does. Marking
            // happens here in the browser; .NET only hears the result once, at the end.
            markTouched();
        }

        function onKeyDown(e) {
            if (e.key === 'Escape' && band) {
                cancel();
            }
        }

        function cancel() {
            window.removeEventListener('pointermove', onPointerMove);
            window.removeEventListener('pointerup', onPointerUp);
            window.removeEventListener('pointercancel', cancel);
            window.removeEventListener('keydown', onKeyDown);
            stopAutoScroll();
            clearMarks();
            band?.remove();
            band = null;
            started = false;
            hit = [];
        }

        async function onPointerUp() {
            const moved = started;
            const touched = hit.slice();
            cancel();

            if (moved) {
                await dotnet.invokeMethodAsync('RubberBandSelected', touched, additive);
            } else if (!additive) {
                // A press on the free space that did not turn into a drag drops the selection, the way a file
                // explorer behaves. The dock renders an overlay over the panel, so a plain click handler in
                // .NET never sees this - the pointer does.
                await dotnet.invokeMethodAsync('RubberBandSelected', [], false);
            }
        }

        if (rubberBand) {
            container.addEventListener('pointerdown', onPointerDown);
        }

        return {
            dispose: () => {
                cancel();
                container.removeEventListener('pointerdown', onPointerDown);
                container.removeEventListener('dragover', onDragOver);
                container.removeEventListener('dragleave', onDragLeave);
                document.removeEventListener('dragend', stopAutoScroll);
                document.removeEventListener('drop', stopAutoScroll);
                window.removeEventListener('pointermove', onPointerMove);
                window.removeEventListener('pointerup', onPointerUp);
                stopAutoScroll();
                band?.remove();
            }
        };
    }
};

class MudExFileSystemAccess {

    // Handles cannot cross the interop boundary, so they stay here and .NET refers to them by id. The id is
    // the path from the picked root ("/", "/docs", "/docs/a.txt"), not an incrementing counter: re-listing a
    // directory the user already visited overwrites the same key instead of minting a new one, so the map
    // stays bounded to the distinct paths of the current tree instead of growing for the page's whole
    // lifetime. Picking a new root clears it outright, so switching folders doesn't pile the old tree on top.
    static _handles = {};

    static _fileHandles = {};

    static async _pickSaveHandle(suggestedName, mimeType) {
        const dot = suggestedName.lastIndexOf('.');
        const options = { suggestedName };
        if (dot >= 0 && mimeType) {
            options.types = [{ description: suggestedName.substring(dot + 1).toUpperCase(), accept: { [mimeType]: [suggestedName.substring(dot)] } }];
        }
        try {
            return await window.showSaveFilePicker(options);
        } catch (e) {
            if (e && e.name === 'AbortError') {
                return null;
            }
            throw e;
        }
    }

    static async _writeHandle(handle, buffer) {
        const writable = await handle.createWritable();
        await writable.write(buffer);
        await writable.close();
    }

    static async _download(streamRef, suggestedName, mimeType) {
        const buffer = await streamRef.arrayBuffer();
        const url = URL.createObjectURL(new Blob([buffer], { type: mimeType }));
        const link = document.createElement('a');
        link.href = url;
        link.download = suggestedName;
        document.body.appendChild(link);
        link.click();
        link.remove();
        setTimeout(() => URL.revokeObjectURL(url), 10000);
        return { handleId: null, fileName: suggestedName, target: 'Download' };
    }

    static async _pickOrDownload(streamRef, suggestedName, mimeType) {
        try {
            return { handle: await MudExFileSystemAccess._pickSaveHandle(suggestedName, mimeType) };
        } catch (e) {
            if (e && (e.name === 'SecurityError' || e.name === 'NotAllowedError')) {
                return { download: await MudExFileSystemAccess._download(streamRef, suggestedName, mimeType) };
            }
            throw e;
        }
    }

    static async saveFile(handleId, streamRef, suggestedName, mimeType) {
        let handle = handleId ? MudExFileSystemAccess._fileHandles[handleId] : null;
        const reused = !!handle;
        if (!handle && typeof window.showSaveFilePicker !== 'function') {
            return await MudExFileSystemAccess._download(streamRef, suggestedName, mimeType);
        }
        if (!handle) {
            const picked = await MudExFileSystemAccess._pickOrDownload(streamRef, suggestedName, mimeType);
            if (picked.download || !picked.handle) {
                return picked.download ?? null;
            }
            handle = picked.handle;
        }
        const buffer = await streamRef.arrayBuffer();
        try {
            await MudExFileSystemAccess._writeHandle(handle, buffer);
        } catch (e) {
            if (!reused || !e || (e.name !== 'NotAllowedError' && e.name !== 'NotFoundError')) {
                throw e;
            }
            delete MudExFileSystemAccess._fileHandles[handleId];
            const picked = await MudExFileSystemAccess._pickOrDownload({ arrayBuffer: async () => buffer }, suggestedName, mimeType);
            if (picked.download || !picked.handle) {
                return picked.download ?? null;
            }
            handle = picked.handle;
            await MudExFileSystemAccess._writeHandle(handle, buffer);
            handleId = null;
        }
        if (!handleId) {
            handleId = crypto.randomUUID();
        }
        MudExFileSystemAccess._fileHandles[handleId] = handle;
        return { handleId, fileName: handle.name, target: 'Local' };
    }

    static _openedFile(handleId, file) {
        return { handleId, fileName: file.name, contentType: file.type || null, content: DotNet.createJSStreamReference(file) };
    }

    static _openWithInput(formats) {
        return new Promise(resolve => {
            const input = document.createElement('input');
            input.type = 'file';
            input.accept = formats.flatMap(f => [f.extension ? '.' + f.extension : null, f.contentType]).filter(Boolean).join(',');
            input.addEventListener('change', () => resolve(input.files.length ? MudExFileSystemAccess._openedFile(null, input.files[0]) : null));
            input.addEventListener('cancel', () => resolve(null));
            input.click();
        });
    }

    static async openFile(formats) {
        formats = formats || [];
        if (typeof window.showOpenFilePicker !== 'function') {
            return await MudExFileSystemAccess._openWithInput(formats);
        }
        const types = formats.filter(f => f.extension).map(f => ({
            description: f.name || f.extension.toUpperCase(),
            accept: { [f.contentType || 'application/octet-stream']: ['.' + f.extension] }
        }));
        let handle;
        try {
            [handle] = await window.showOpenFilePicker(types.length ? { types } : {});
        } catch (e) {
            if (e && e.name === 'AbortError') {
                return null;
            }
            throw e;
        }
        const handleId = crypto.randomUUID();
        MudExFileSystemAccess._fileHandles[handleId] = handle;
        return MudExFileSystemAccess._openedFile(handleId, await handle.getFile());
    }

    static releaseFile(handleId) {
        delete MudExFileSystemAccess._fileHandles[handleId];
    }

    static isSupported() {
        return typeof window.showDirectoryPicker === 'function';
    }

    /** Opens the picker. Returns the root entry, or null when the user cancelled. */
    static async pickDirectory(writable) {
        if (!MudExFileSystemAccess.isSupported()) {
            return null;
        }
        try {
            const handle = await window.showDirectoryPicker({ mode: writable ? 'readwrite' : 'read' });
            MudExFileSystemAccess._handles = { '/': handle };
            return { id: '/', name: handle.name, writable: await MudExFileSystemAccess.canWrite(handle) };
        } catch (e) {
            // AbortError is the user closing the dialog - not an error worth reporting
            if (e && e.name === 'AbortError') {
                return null;
            }
            throw e;
        }
    }

    static async canWrite(handle) {
        if (!handle.queryPermission) {
            return false;
        }
        return (await handle.queryPermission({ mode: 'readwrite' })) === 'granted';
    }

    static async listDirectory(handleId) {
        const handle = MudExFileSystemAccess._handles[handleId];
        if (!handle) {
            return [];
        }

        const entries = [];
        for await (const [name, child] of handle.entries()) {
            const id = handleId === '/' ? '/' + name : handleId + '/' + name;
            MudExFileSystemAccess._handles[id] = child;

            const isDirectory = child.kind === 'directory';
            let size = 0;
            let lastModified = null;
            let contentType = null;
            if (!isDirectory) {
                const file = await child.getFile();
                size = file.size;
                lastModified = new Date(file.lastModified).toISOString();
                contentType = file.type || null;
            }
            entries.push({ id, name, isDirectory, size, lastModified, contentType });
        }
        return entries;
    }

    /** Returns a blob url for a file handle. The caller revokes it. */
    static async createFileUrl(handleId) {
        const handle = MudExFileSystemAccess._handles[handleId];
        if (!handle || handle.kind !== 'file') {
            return null;
        }
        return URL.createObjectURL(await handle.getFile());
    }

    static revokeUrl(url) {
        URL.revokeObjectURL(url);
    }

    static _join(parentHandleId, name) {
        return parentHandleId === '/' ? '/' + name : parentHandleId + '/' + name;
    }

    // Drops a handle and everything below it from the map. Ids are paths, so a moved or deleted directory
    // takes its whole subtree's keys with it - leaving them would let a later lookup resolve a path that no
    // longer exists.
    static _forget(handleId) {
        const prefix = handleId === '/' ? '/' : handleId + '/';
        Object.keys(MudExFileSystemAccess._handles).forEach(key => {
            if (key === handleId || key.startsWith(prefix)) {
                delete MudExFileSystemAccess._handles[key];
            }
        });
    }

    static async _entry(id, name, handle) {
        MudExFileSystemAccess._handles[id] = handle;
        if (handle.kind === 'directory') {
            return { id, name, isDirectory: true, size: 0, lastModified: null, contentType: null };
        }
        const file = await handle.getFile();
        return {
            id,
            name,
            isDirectory: false,
            size: file.size,
            lastModified: new Date(file.lastModified).toISOString(),
            contentType: file.type || null
        };
    }

    /** True when the directory already holds an entry of that name, whatever kind it is. */
    static async entryExists(parentHandleId, name) {
        const parent = MudExFileSystemAccess._handles[parentHandleId];
        if (!parent || parent.kind !== 'directory') {
            return false;
        }
        try {
            await parent.getFileHandle(name);
            return true;
        } catch (e) {
            // not a file - fall through and try a directory
        }
        try {
            await parent.getDirectoryHandle(name);
            return true;
        } catch (e) {
            return false;
        }
    }

    static async createDirectory(parentHandleId, name) {
        const parent = MudExFileSystemAccess._handles[parentHandleId];
        if (!parent || parent.kind !== 'directory') {
            return null;
        }
        const handle = await parent.getDirectoryHandle(name, { create: true });
        return await MudExFileSystemAccess._entry(MudExFileSystemAccess._join(parentHandleId, name), name, handle);
    }

    /**
     * Writes a file into the directory. The content arrives as a DotNetStreamReference so the bytes are
     * transferred as a binary stream instead of being base64'd through the JSON interop channel.
     */
    static async writeFile(parentHandleId, name, streamRef) {
        const parent = MudExFileSystemAccess._handles[parentHandleId];
        if (!parent || parent.kind !== 'directory') {
            return null;
        }
        const buffer = await streamRef.arrayBuffer();
        const handle = await parent.getFileHandle(name, { create: true });
        const writable = await handle.createWritable();
        await writable.write(buffer);
        await writable.close();
        return await MudExFileSystemAccess._entry(MudExFileSystemAccess._join(parentHandleId, name), name, handle);
    }

    static async remove(handleId) {
        const handle = MudExFileSystemAccess._handles[handleId];
        if (!handle) {
            return false;
        }
        if (typeof handle.remove === 'function') {
            await handle.remove({ recursive: true });
        } else {
            const cut = handleId.lastIndexOf('/');
            const parent = MudExFileSystemAccess._handles[cut <= 0 ? '/' : handleId.substring(0, cut)];
            if (!parent) {
                return false;
            }
            await parent.removeEntry(handle.name, { recursive: true });
        }
        MudExFileSystemAccess._forget(handleId);
        return true;
    }

    /**
     * Moves or renames an entry. Files use the browser's own move(), which is atomic. Directories have no
     * move(), so they are copied and only then removed - a failed copy leaves the original untouched.
     */
    static async moveEntry(handleId, targetDirHandleId, newName) {
        const handle = MudExFileSystemAccess._handles[handleId];
        const target = MudExFileSystemAccess._handles[targetDirHandleId];
        if (!handle || !target || target.kind !== 'directory') {
            return null;
        }

        const name = newName || handle.name;
        if (handle.kind === 'file' && typeof handle.move === 'function') {
            await handle.move(target, name);
            MudExFileSystemAccess._forget(handleId);
        } else {
            await MudExFileSystemAccess._copyInto(handle, target, name);
            await MudExFileSystemAccess.remove(handleId);
        }

        const id = MudExFileSystemAccess._join(targetDirHandleId, name);
        const moved = handle.kind === 'directory'
            ? await target.getDirectoryHandle(name)
            : await target.getFileHandle(name);
        return await MudExFileSystemAccess._entry(id, name, moved);
    }

    static async _copyInto(handle, targetDir, name) {
        if (handle.kind === 'file') {
            const file = await handle.getFile();
            const dest = await targetDir.getFileHandle(name, { create: true });
            const writable = await dest.createWritable();
            await writable.write(file);
            await writable.close();
            return dest;
        }

        const dest = await targetDir.getDirectoryHandle(name, { create: true });
        for await (const [childName, child] of handle.entries()) {
            await MudExFileSystemAccess._copyInto(child, dest, childName);
        }
        return dest;
    }

    /** Relative paths of the files an <input webkitdirectory> collected, in the order of input.files. */
    static relativePaths(inputElement) {
        const files = inputElement && inputElement.files ? inputElement.files : [];
        return Array.from(files).map(f => ({
            relativePath: f.webkitRelativePath || f.name,
            size: f.size,
            lastModified: new Date(f.lastModified).toISOString(),
            contentType: f.type || null
        }));
    }
}

window.MudExFileSystemAccess = MudExFileSystemAccess;

class MudExNumber {
    static constrain(number, min, max) {
        var x = parseFloat(number);
        if (min === null) {
            min = number;
        }

        if (max === null) {
            max = number;
        }
        return (x < min) ? min : ((x > max) ? max : x);
    }

    static async md5(email) {
        return Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256', new TextEncoder().encode(email.trim().toLowerCase()))))
            .map(b => b.toString(16).padStart(2, '0'))
            .join('');
    }

}

window.MudExNumber = MudExNumber;
class MudExObserver {
    static observer = null;
    static observedElements = new Map();

    static initObserver() {
        if (MudExObserver.observer == null) {
            MudExObserver.observer = new IntersectionObserver((entries) => {
                entries.forEach(async entry => {
                    const dotNetHelper = MudExObserver.observedElements.get(entry.target);
                    const applyStylesFirst = entry.target.getAttribute('data-apply-styles-first') === 'true';
                    const isVirtualized = entry.target.getAttribute('data-virtualize') === 'true';

                    if (dotNetHelper && (!applyStylesFirst || !isVirtualized)) {
                        await dotNetHelper.invokeMethodAsync('OnVisibilityChanged', entry.isIntersecting);
                    }

                    if (!isVirtualized) return;

                    const intersectStyle = entry.target.getAttribute('data-intersect-style') || '';
                    const noIntersectStyle = entry.target.getAttribute('data-no-intersect-style') || '';
                    const intersectClass = entry.target.getAttribute('data-intersect-class') || '';
                    const noIntersectClass = entry.target.getAttribute('data-no-intersect-class') || '';

                    entry.target.setAttribute('data-intersecting', entry.isIntersecting);

                    if (entry.isIntersecting) {
                        entry.target.style.cssText += intersectStyle;
                        entry.target.style.cssText = entry.target.style.cssText.replace(noIntersectStyle, '');
                        if(intersectClass)
                            entry.target.classList.add(...intersectClass.split(' '));
                        if(noIntersectClass)
                            entry.target.classList.remove(...noIntersectClass.split(' '));
                    }
                    else {
                        entry.target.style.cssText += noIntersectStyle;
                        entry.target.style.cssText = entry.target.style.cssText.replace(intersectStyle, '');
                        if(noIntersectClass)
                            entry.target.classList.add(...noIntersectClass.split(' '));
                        if(intersectClass)
                            entry.target.classList.remove(...intersectClass.split(' '));
                    }

                    if (dotNetHelper && applyStylesFirst) {
                        await dotNetHelper.invokeMethodAsync('OnVisibilityChanged', entry.isIntersecting);
                    }

                });
            });
        }
    }



    static observeVisibility(elementOrSelector, dotNetHelper) {
        MudExObserver.initObserver();

        const element = MudExObserver.getElement(elementOrSelector);
        if (!element) return;

        MudExObserver.observedElements.set(element, dotNetHelper);
        MudExObserver.observer.observe(element);
    }

    static unObserveVisibility(elementOrSelector) {
        const element = MudExObserver.getElement(elementOrSelector);
        if (!element || !MudExObserver.observedElements.has(element)) return;

        MudExObserver.observer.unobserve(element);
        MudExObserver.observedElements.delete(element);
    }

    static getElement(elementOrSelector) {
        if (typeof elementOrSelector === 'string') {
            return document.querySelector(elementOrSelector) || document.getElementById(elementOrSelector);
        } else if (elementOrSelector instanceof Element) {
            return elementOrSelector;
        } else {
            return null;
        }
    }
}

window.MudExObserver = MudExObserver;
/**
 * PBES2 decryption for MudExFileDisplayCertificate.
 *
 * The browser runtime of .NET has no symmetric ciphers, so a password protected pfx cannot be opened from
 * managed code alone - it fails with "unknown algorithm identifier 1.2.840.113549.1.5.13", which is PBES2.
 * The browser itself has PBKDF2 and AES-CBC in SubtleCrypto, so C# parses the container and asks here for the
 * one step it cannot do. Everything crosses the boundary as base64.
 */
window.MudExPkcs12 = {
    /**
     * Derives the key from the password and decrypts the content.
     *
     * @param password the password as typed
     * @param saltBase64 salt of the key derivation
     * @param iterations iteration count of the key derivation
     * @param hash digest of the pseudo random function: SHA-1, SHA-256, SHA-384 or SHA-512
     * @param keyBits length of the derived key in bits: 128, 192 or 256
     * @param ivBase64 initialisation vector of the cipher
     * @param dataBase64 the encrypted content
     * @returns the plaintext as base64, or null when the password does not fit
     */
    decryptPbes2: async function (password, saltBase64, iterations, hash, keyBits, ivBase64, dataBase64) {
        try {
            const material = await crypto.subtle.importKey(
                'raw', new TextEncoder().encode(password), 'PBKDF2', false, ['deriveKey']);

            const key = await crypto.subtle.deriveKey(
                { name: 'PBKDF2', salt: toBytes(saltBase64), iterations: iterations, hash: hash },
                material,
                { name: 'AES-CBC', length: keyBits },
                false,
                ['decrypt']);

            const plain = await crypto.subtle.decrypt(
                { name: 'AES-CBC', iv: toBytes(ivBase64) }, key, toBytes(dataBase64));

            return toBase64(new Uint8Array(plain));
        } catch (e) {
            // A wrong password fails the padding check, which is how the caller learns it was wrong.
            return null;
        }
    }
};

function toBytes(base64) {
    const binary = atob(base64);
    const bytes = new Uint8Array(binary.length);
    for (let i = 0; i < binary.length; i++) {
        bytes[i] = binary.charCodeAt(i);
    }
    return bytes;
}

function toBase64(bytes) {
    let binary = '';
    // Chunked, because spreading a large array into fromCharCode blows the argument limit.
    for (let i = 0; i < bytes.length; i += 0x8000) {
        binary += String.fromCharCode.apply(null, bytes.subarray(i, i + 0x8000));
    }
    return btoa(binary);
}

class MudExScriptLoader {

    // Promises per url, so two components asking for the same library share one download
    static _pending = {};

    /**
     * Loads a classic (non module) script and resolves once it has actually executed.
     *
     * UMD builds such as three.js and Leaflet register themselves with an AMD loader when a global "define"
     * exists - and a host page carrying monaco's loader has one. "define" is therefore hidden for exactly the
     * duration of the load so the library falls back to its browser global.
     */
    static loadScript(url) {
        if (this._pending[url]) {
            return this._pending[url];
        }

        this._pending[url] = new Promise((resolve, reject) => {
            const existing = document.querySelector(`script[data-mudex-src="${url}"]`);
            if (existing) {
                resolve();
                return;
            }

            const savedDefine = window.define;
            const restore = () => { window.define = savedDefine; };

            const element = document.createElement('script');
            element.src = url;
            element.async = false;
            element.dataset.mudexSrc = url;
            element.onload = () => { restore(); resolve(); };
            element.onerror = () => {
                restore();
                delete MudExScriptLoader._pending[url];
                reject(new Error('Failed to load ' + url));
            };

            window.define = undefined;
            document.head.appendChild(element);
        });

        return this._pending[url];
    }

    /**
     * Loads the given scripts strictly one after another. Loaders that extend a base library (three.js addons,
     * Leaflet plugins) must not race their base, so this never parallelizes.
     */
    static async loadScripts(urls) {
        for (const url of urls) {
            await this.loadScript(url);
        }
    }

    /**
     * Adds a stylesheet once. Resolves when it is applied, but a failing stylesheet only warns: a missing
     * stylesheet degrades the look, it must not stop the viewer from rendering.
     */
    static loadStyle(url) {
        const key = 'style:' + url;
        if (this._pending[key]) {
            return this._pending[key];
        }

        this._pending[key] = new Promise(resolve => {
            if (document.querySelector(`link[data-mudex-src="${url}"]`)) {
                resolve();
                return;
            }

            const element = document.createElement('link');
            element.rel = 'stylesheet';
            element.href = url;
            element.dataset.mudexSrc = url;
            element.onload = () => resolve();
            element.onerror = () => {
                console.warn('MudExScriptLoader: stylesheet failed to load', url);
                resolve();
            };
            document.head.appendChild(element);
        });

        return this._pending[key];
    }

    /**
     * Resolves a dotted global path, e.g. "THREE.OrbitControls".
     */
    static resolve(path) {
        return path.split('.').reduce((value, part) => (value == null ? value : value[part]), window);
    }

    /**
     * Loads the scripts and then asserts that every expected global really is there. A UMD build that took an
     * unexpected branch loads without error but leaves nothing behind, and the failure would otherwise only
     * show up later as a bare "X is not defined" inside the viewer.
     */
    static async require(urls, globals) {
        await this.loadScripts(urls);

        const missing = (globals || []).filter(name => this.resolve(name) === undefined);
        if (missing.length) {
            throw new Error('Loaded ' + urls.length + ' script(s) but these globals are missing: ' + missing.join(', '));
        }
    }
}

window.MudExScriptLoader = MudExScriptLoader;

class MudExSpeechRecognition {
    static recordings = {};

    static async startRecording(options, callback) {
        if (!this.isSupported()) {
            console.error("Speech Recognition or MediaRecorder is not supported in this browser.");
            return null;
        }        
        const id = this.generateUniqueId();
        const { recognition, stream } = await this.setupRecognition(options, id, callback);
        const mediaRecorder = this.setupMediaRecorder(stream, callback, id);

        recognition.onresult = (event) => this.handleRecognitionResult(event, id, callback);
        recognition.onend = () => this.handleRecognitionEnd(mediaRecorder, id, callback);

        mediaRecorder.start();
        recognition.start();

        this.recordings[id] = { recognition, mediaRecorder, options };
        return id;
    }

    static isSupported() {
        return 'webkitSpeechRecognition' in window && navigator.mediaDevices && navigator.mediaDevices.getUserMedia;
    }

    static generateUniqueId() {
        return `${new Date().getTime()}`;
    }

    static async setupRecognition(options, id, callback) {
        const recognition = new webkitSpeechRecognition();
        if (options?.lang) { 
            recognition.lang = options.lang;
        }
        recognition.continuous = options.continuous;
        recognition.interimResults = options.interimResults;

        var deviceId = typeof options?.device === 'string' ? options.device : options.device?.deviceId;
        
        const audioOptions = deviceId ? { audio: { deviceId: { exact: deviceId } } } : { audio: true };
        const stream = await navigator.mediaDevices.getUserMedia(audioOptions);
        return { recognition, stream };
    }

    static async getAvailableAudioDevices() {
        try {
            await navigator.mediaDevices.getUserMedia({ video: false, audio: true });
        } catch (e) { } 
        const devices = await navigator.mediaDevices.enumerateDevices();
        return devices.filter(device => device.kind === 'audioinput');
    }

    static setupMediaRecorder(stream, callback, id) {
        const mediaRecorder = new MediaRecorder(stream);
        const audioChunks = [];

        mediaRecorder.ondataavailable = event => audioChunks.push(event.data);
        mediaRecorder.onstop = async () => this.saveAudioData(audioChunks, callback, id);

        return mediaRecorder;
    }

    static async saveAudioData(audioChunks, callback, id) {
        const audioBlob = new Blob(audioChunks);
        const audioArrayBuffer = await audioBlob.arrayBuffer();
        const audioByteArray = new Uint8Array(audioArrayBuffer);
        
        if (callback['invokeMethodAsync']) {
            callback.invokeMethodAsync('Invoke', { ...this.recordings[id]?.lastParam, audioData: audioByteArray });
        }

        delete this.recordings[id];
    }

    static handleRecognitionResult(event, id, callback) {
        let options = this.recordings[id]?.options;
        let transcript = '';
        let partialTranscript = '';
        let isFinal = false;

        for (let i = event.resultIndex; i < event.results.length; ++i) {
            transcript += (partialTranscript = event.results[i][0].transcript);
            if (event.results[i].isFinal) {
                isFinal = true;
            }
        }

        let result = {
            transcript: transcript,
            transcriptChanges: partialTranscript,
            isFinalResult: isFinal,
            options: options
        };

        if (this.recordings && this.recordings[id]) {
            this.recordings[id].lastParam = result;
        }

        if (!options || !options.finalResultsOnly || isFinal) {
            if (callback['invokeMethodAsync']) {
                callback.invokeMethodAsync('Invoke', result);
            }
        }
    }

    static handleRecognitionEnd(mediaRecorder, id, callback) {
        mediaRecorder.stop();
        if (callback['invokeMethodAsync']) {
            callback.invokeMethodAsync('OnStopped', id);
        }
    }

    static stopRecording(id) {
        const recording = this.recordings[id];
        if (recording) {
            recording.recognition.stop();
            recording.mediaRecorder.stop();
        }
    }

    static stopAllRecordings() {
        Object.keys(this.recordings).forEach(id => this.stopRecording(id));
    }
}

window.MudExSpeechRecognition = MudExSpeechRecognition;

class MudExUriHelper {
    static createBlobUrlFromByteArray(byteArray, mimeType) {
        const blob = new Blob([new Uint8Array(byteArray)], { type: mimeType });
        return URL.createObjectURL(blob);
    }

    static async readBlobAsText(blobUrl) {
        const response = await fetch(blobUrl);
        const blob = await response.blob();
        return await blob.text();
    }

    static async readBlobAsByteArray(blobUrl) {
        const response = await fetch(blobUrl);
        const blob = await response.blob();
        return await this.blobToByteArray(blob);

        // The following code works in general, but raises errors on serverside rendering
        //const arrayBuffer = await blob.arrayBuffer();
        //return Array.from(new Uint8Array(arrayBuffer));
    }

    static blobToByteArray(blob) {
        return new Promise((resolve, reject) => {
            const reader = new FileReader();
            reader.onload = function () {
                const arrayBuffer = this.result;
                const byteArray = new Uint8Array(arrayBuffer);
                resolve(byteArray);
            };
            reader.onerror = reject;
            reader.readAsArrayBuffer(blob);
        });
    }

    static blobToBase64(blob) {
        return new Promise((resolve, reject) => {
            const reader = new FileReader();
            reader.onload = function () {
                const base64String = btoa(String.fromCharCode(...new Uint8Array(this.result)));
                resolve(base64String);
            };
            reader.onerror = reject;
            reader.readAsArrayBuffer(blob);
        });
    }

    static revokeBlobUrl(blobUrl) {
        URL.revokeObjectURL(blobUrl);
    }
}

window.MudExUriHelper = MudExUriHelper;
class MudExDialogHandlerBase {
    constructor(options, dotNet, dotNetService, onDone) {
        this.options = options;
        this.dotNet = dotNet;
        this.dotNetService = dotNetService;
        this.onDone = onDone;

        this.mudDialogSelector = options.mudDialogSelector || '.mud-dialog:not([data-mud-extended=true])';
        this.mudDialogHeaderSelector = options.mudDialogHeaderSelector || '.mud-dialog-title';
        this._updateDialog(document.querySelector(this.mudDialogSelector));
        this.disposed = false;
        MudExDialogHandlerBase._listeners = {};

    }

    order = 99;

    on(eventName, handler) {
        if (!MudExDialogHandlerBase._listeners[eventName]) {
            MudExDialogHandlerBase._listeners[eventName] = [];
        }
        MudExDialogHandlerBase._listeners[eventName].push(handler);
    }

    un(eventName, handler) {
        this.off(eventName, handler);
    }

    off(eventName, handler) {
        if (!MudExDialogHandlerBase._listeners[eventName]) return;
        MudExDialogHandlerBase._listeners[eventName] = MudExDialogHandlerBase._listeners[eventName].filter(h => h !== handler);
    }

    _emit(eventName, ...args) {
        if (!MudExDialogHandlerBase._listeners[eventName]) return;
        for (const handler of MudExDialogHandlerBase._listeners[eventName]) {
            try {
                handler(...args);
            } catch (e) {
                console.error(e);
            }
        }
    }

    async raiseDialogEvent(eventName) {
        // Get viewport dimensions
        var windowHeight = window.innerHeight || document.documentElement.clientHeight;
        var windowWidth = window.innerWidth || document.documentElement.clientWidth;

        // Get scroll positions
        var scrollX = window.pageXOffset || document.documentElement.scrollLeft;
        var scrollY = window.pageYOffset || document.documentElement.scrollTop;

        // Extend the rect object with new properties
        var extendedRect = {
            windowHeight: windowHeight,
            windowWidth: windowWidth,
            scrollX: scrollX,
            scrollY: scrollY
        };
        var result = null;
        const rect = Object.assign(extendedRect, JSON.parse(JSON.stringify(this.dialog.getBoundingClientRect())));        
        if (this.dotNetService) {
            result = await this.dotNetService.invokeMethodAsync('PublishEvent', eventName, this.dialog.id, this.dotNet, rect);
        }
        this._emit(eventName, {
            dialogId: this.dialog.id,
            dialog: this.dialog,
            rect
        });
        return result;
    }

    restoreSizeConstraintsIf() {
        if (!this.options.keepMaxSizeConstraints && this._savedMaxConstraints) {
            if (this._savedMaxConstraints?.maxWidth)
                this.dialog.style.maxWidth = this._savedMaxConstraints.maxWidth;
            else
                this.dialog.style.removeProperty('max-width');

            if (this._savedMaxConstraints?.maxHeight)
                this.dialog.style.maxHeight = this._savedMaxConstraints.maxHeight;
            else
                this.dialog.style.removeProperty('max-height');
            this._savedMaxConstraints = null;
        }
    }

    removeSizeConstraintsIf() {
        if (!this.options.keepMaxSizeConstraints) {
            this._savedMaxConstraints = {
                maxWidth: this.dialog.style.maxWidth,
                maxHeight: this.dialog.style.maxHeight
            };
            //this.dialog.style.maxWidth = 'unset';
            //this.dialog.style.maxHeight = 'unset';
            this.dialog.style.maxWidth = 'none';
            this.dialog.style.maxHeight = 'none';
        }
    }

    isInternalHandler() {
        return this.dialog.getAttribute('data-mud-ex-internal-handler') === 'true';
    }

    setRelativeIf() {
        if (this.options.keepRelations && MudExDomHelper.toRelative) {
            this.dialog.setAttribute('data-mud-ex-internal-handler', 'true');

            var observer = this.getHandler(MudExDialogResizeHandler)?.resizeObserver;
            if (observer) {
                observer.unobserve(this.dialog);
            }
            MudExDomHelper.toRelative(this.dialog);
            if (observer) {
                observer.observe(this.dialog);
            }
            this.removeInternalHandler();
        }
    }

    removeInternalHandler() {
        setTimeout(() => this.dialog.removeAttribute('data-mud-ex-internal-handler'), 100);
    }

    getAnimationDuration() {
        return (this.options.animationTotalDurationInMs ?? this.options.animationDurationInMs) + 150;
    }

    awaitAnimation(callback) {
        setTimeout(() => callback(this.dialog), this.getAnimationDuration());
    }

    handle(dialog) {
        this._updateDialog(dialog);
    }

    handleAll(dialog) {
        const handlers = this.getHandlers();
        handlers.forEach(handlerInstance => {
            handlerInstance.handle(dialog);
            handlerInstance._handlersCache = this._handlersCache;
        });
    }

    dispose() {
        debugger;
        this.disposed = true;
        this._handlersCache.forEach(handlerInstance => {
            if (!handlerInstance.disposed) {
                handlerInstance.dispose();
            }
        });
        delete this._handlersCache;
        delete this.dialog;
        delete this.dialogHeader;
        delete this.dotNet;
        delete this.dotNetService;
        delete this.onDone;
        delete this.options;
        
    }

    getHandlers() {
        if (this._handlersCache) {
            return this._handlersCache;
        }

        const handlerInstances = [];

        for (const key in window) {
            if (window.hasOwnProperty(key) && typeof window[key] === 'function') {
                try {
                    const superClass = Object.getPrototypeOf(window[key].prototype);
                    if (superClass && superClass.constructor === MudExDialogHandlerBase && window[key].prototype.constructor !== this.constructor) {
                        const instance = new window[key](this.options, this.dotNet, this.dotNetService, this.onDone);
                        handlerInstances.push(instance);
                    }
                } catch (error) {
                    // Ignore errors caused by non-class objects
                }
            }
        }

        this._handlersCache = handlerInstances.sort((a, b) => a.order - b.order);
        return handlerInstances;
    }

    getHandler(HandlerClass) {
        return this.getHandlers().find(handlerInstance => handlerInstance instanceof HandlerClass);
    }

    _updateDialog(dialog) {
        this.dialog = dialog || this.dialog;
        if (this.dialog) {
            this.dialog.style.position = 'absolute';
            //this.setRelativeIf();
            this.dialog.options = this.options; 
            this.dialogHeader = this.dialog.querySelector(this.mudDialogHeaderSelector);
            this.dialogTitleEl = this.dialog.querySelector('.mud-dialog-title');
            this.dialogTitle = this.dialogTitleEl ? this.dialogTitleEl.innerText.trim() : '';
            this.dialogId = this.dialog.id;
            this.dialogContainerReference = this.dialog.parentElement;
            if (this.dialogContainerReference) { 
                this.dialogOverlay = this.dialogContainerReference.querySelector('.mud-overlay');
            }
        }
    }
}

window.MudExDialogHandlerBase = MudExDialogHandlerBase;
class MudExDialogAnimationHandler extends MudExDialogHandlerBase {
   
    handle(dialog) {
        super.handle(dialog);
        if (this.options.animations != null && Array.isArray(this.options.animations) && this.options.animations.length) {
            this.animate();
            this.awaitAnimation(() => this.raiseDialogEvent('OnAnimated'));
        } else {
            this.raiseDialogEvent('OnAnimated');
        }        

        this.extendCloseEvents();
        
    }

    async checkCanClose() {
        const callbackName = this.options.canCloseCallbackName;
        const reference = this.options.canCloseCallbackReference || this.dotNet;
        if (callbackName && reference) {
            try {
                const result = await reference.invokeMethodAsync(callbackName);
                if (result === false) {
                    return false;
                }
            } catch (e) {
                console.error(e);
            }
        }
        const closeEvent = await this.raiseDialogEvent('OnDialogClosing');
        if (closeEvent?.cancel === true) {
            return false;
        }
        return true;
    }


    extendCloseEvents() {
        const handleCloseEvent = (element) => {
            const handleClick = async (e) => {
                if (!e.__internalDispatched) {
                    e.__internalDispatched = true;
                    e.preventDefault();
                    e.stopPropagation();
                    const canClose = await this.checkCanClose();
                    if (canClose) {
                        setTimeout(() => {
                            element.dispatchEvent(e);
                        }, 1);
                    }
                    return;
                }
                
                if (this.options.animateClose) {
                    this.closeAnimation();
                    element.removeEventListener('click', handleClick);
                    MudExEventHelper.stopFor(e, element, this.options.animationTotalDurationInMs ?? this.options.animationDurationInMs);
                }
            };
            element.addEventListener('click', handleClick);
        };
        
        const closeButton = this.dialog.querySelector('.mud-button-close');
        if (closeButton) {
            handleCloseEvent(closeButton);
        }

        if (this.dialogOverlay && this.options.modal && this.options.backdropClick !== false) {
            handleCloseEvent(this.dialogOverlay);
        }
    }


    animate() {
        // Kept on the element: later handlers overwrite parts of the inline animation (duration 0s), the close animation needs the original.
        this.dialog.dataset.mudExAnimation = this.options.animationStyle;
        MudExDialogAnimationHandler.play(this.dialog, this.options.animationStyle);
    }

    closeAnimation() {
        return MudExDialogAnimationHandler.playCloseAnimation(this.dialog);
    }

    // Restarts the given css animation value on the element and returns the time in ms until its last step ends.
    static play(element, animationStyle, reverse) {
        const ms = v => v.split(',').map(s => parseFloat(s) * (s.trim().endsWith('ms') ? 1 : 1000) || 0);
        // The effects composeAnimations split off are not css animations, "none" does not end them.
        element._mudExSplitAnimations?.forEach(a => a.cancel());
        element._mudExSplitAnimations = [];
        element.style.animation = 'none';
        void element.offsetWidth; // flush, so the same animation names start again
        element.style.animation = animationStyle;
        const computed = getComputedStyle(element);
        const durations = ms(computed.animationDuration), delays = ms(computed.animationDelay);
        const ends = durations.map((d, i) => d + (delays[i % delays.length] || 0));
        const total = Math.max(0, ...ends);
        if (reverse) {
            // Mirror the timeline: the step that ended last leaves first.
            element.style.animationDelay = ends.map(end => `${total - end}ms`).join(',');
            element.style.animationDirection = 'reverse';
            element.style.animationFillMode = 'forwards';
        }
        MudExDialogAnimationHandler.composeAnimations(element);
        return total;
    }

    // Several css animations on one element do not combine: each one that animates transform replaces the transform of the ones before,
    // so "slide + zoom" only zooms. This moves the transform keyframes of every animation into an additive effect, the transforms then stack.
    // Everything else (opacity, clip-path, filter, ...) keeps replacing, adding opacity to the visible dialog would hide every fade.
    static composeAnimations(element, frames = 30) {
        if (!element.getAnimations || typeof CSSAnimation === 'undefined') {
            return;
        }
        // A dialog that is not rendered yet has no animations: they start when it shows, a few frames later. Look again until then.
        if (frames > 0) {
            requestAnimationFrame(() => MudExDialogAnimationHandler.composeAnimations(element, frames - 1));
        }
        const animations = element.getAnimations().filter(a => a instanceof CSSAnimation && a.effect?.target === element);
        if (animations.length < 2) {
            return;
        }
        animations.filter(a => a.effect.composite !== 'add').forEach(animation => {
            const effect = animation.effect;
            const frames = effect.getKeyframes();
            const transforms = frames.filter(f => 'transform' in f).map(f => ({ offset: f.offset, easing: f.easing, transform: f.transform }));
            if (!transforms.length) {
                return;
            }
            const rest = frames
                .map(({ transform, computedOffset, composite, ...others }) => others)
                .filter(f => Object.keys(f).some(k => k !== 'offset' && k !== 'easing'));
            effect.setKeyframes(transforms);
            effect.composite = 'add';
            if (rest.length) {
                const split = new Animation(new KeyframeEffect(element, rest, effect.getTiming()), document.timeline);
                (element._mudExSplitAnimations ??= []).push(split);
                split.play();
            }
        });
    }

    static playCloseAnimation(dialog) {
        if (!dialog) {
            return Promise.resolve();
        }
        const style = dialog.dataset.mudExAnimation || dialog.style.animation;
        const delay = (style && MudExDialogAnimationHandler.play(dialog, style, true)) || 500;
        return new Promise((resolve) => {
            setTimeout(() => {
                dialog.classList.add('mud-ex-dialog-initial');
                resolve();
            }, delay);
        });
    }


}


window.MudExDialogAnimationHandler = MudExDialogAnimationHandler;
class MudExDialogButtonHandler extends MudExDialogHandlerBase {

    handle(dialog) {
        super.handle(dialog);
        if (this.options.maximizeButton && this.dialogHeader) {
            this.dialogHeader.addEventListener('dblclick', this.onDoubleClick.bind(this));
        }
        if (this.options.buttons && this.options.buttons.length) {
            var dialogButtonWrapper = document.createElement('div');
            dialogButtonWrapper.classList.add('mud-ex-dialog-header-actions');
            if (!this.options.closeButton) {
                dialogButtonWrapper.style.right = '8px'; // No close button, so we need to move the buttons to the right (48 - button width of 40)
            }

            if (this.dialogHeader) {
                dialogButtonWrapper = this.dialogHeader.insertAdjacentElement('beforeend', dialogButtonWrapper);
            }
            this.options.buttons.reverse().forEach(b => {
                if (dialogButtonWrapper) {
                    dialogButtonWrapper.insertAdjacentHTML('beforeend', b.html);
                    var btnEl = dialogButtonWrapper.querySelector('#' + b.id);
                    btnEl.onclick = () => {
                        if (b.id.indexOf('mud-button-maximize') >= 0) {
                            this.getHandler(MudExDialogPositionHandler).maximize();
                            return;
                        }
                        if (b.id.indexOf('mud-button-minimize') >= 0) {
                            this.getHandler(MudExDialogPositionHandler).minimize();
                            return;

                        } else if (b.callBackReference && b.callbackName) {
                            b.callBackReference.invokeMethodAsync(b.callbackName);
                        }
                    }
                }
            });
        }
    }

    onDoubleClick(e) {
        if (this.dialogHeader && MudExEventHelper.isWithin(e, this.dialogHeader)) {
            this.getHandler(MudExDialogPositionHandler).maximize();
        }
    }

    dispose() {
        if (this.dialogHeader) {
            this.dialogHeader.removeEventListener('dblclick', this.onDoubleClick);
        }
    }
}


window.MudExDialogButtonHandler = MudExDialogButtonHandler;
class MudExDialogDragHandler extends MudExDialogHandlerBase {
    static Direction = {
        LEFT: 'left',
        RIGHT: 'right',
        TOP: 'top',
        BOTTOM: 'bottom',
        TOP_HALF: 'top-half',
        TOP_LEFT: 'top-left',
        TOP_RIGHT: 'top-right',
        BOTTOM_LEFT: 'bottom-left',
        BOTTOM_RIGHT: 'bottom-right',
        CUSTOM_HEIGHT: 'custom-height',
        CUSTOM_WIDTH: 'custom-width'
    };
    static DragMode = {
        NONE: 0,
        DRAG: 1,
        DRAG_WITHOUT_BOUNDS: 2,
        SNAP: 3
    };

    constructor(options, dotNet, dotNetService, onDone) {
        super(options, dotNet, dotNetService, onDone);
        this.snapAnimationDuration = 200;
        this.snappedTo = null;
        this._preSnapState = null;
        this._preview = null;
        this._handlers = [];
        this._threshold = 20;
        this._thresholdTopHalf = 80;
        this._transition = `all ${this.snapAnimationDuration}ms ease`;
        this._isDragging = false;
        this.animateSnap = true;
        this._snapPreviewClassName = 'snap-preview';
        this._savedMaxConstraints = null;

        this._touchMoveThreshold = 10;
    }

    handle(dialog) {
        super.handle(dialog);
        if (!this.dialog) return;
        const container = document.body;
        this._cleanupHandlers();
        switch (this.options.dragMode) {
            case MudExDialogDragHandler.DragMode.DRAG:
                this._attachDrag(this.dialog, this.dialogHeader, container, false);
                break;
            case MudExDialogDragHandler.DragMode.DRAG_WITHOUT_BOUNDS:
                this._attachDrag(this.dialog, this.dialogHeader, container, true);
                break;
            case MudExDialogDragHandler.DragMode.SNAP:
                this._createPreview(container);
                this._attachResizeSnap();
                this._attachMouseSnap();
                this._attachTouchSnap();
                this._attachKeySnap();
                this._attachResizeHandler();
                break;
        }
    }

    // ---- DRAG-ATTACHER ----
    _attachDrag(dialogEl, headerEl, container, disableBoundCheck) {
        const target = headerEl || dialogEl;
        target.style.cursor = 'move';

        // Shared State for both input methods:
        let startPos = { x: 0, y: 0 };
        let cursorPos = { x: 0, y: 0 };
        let dragging = false;
        let touchId = null;
        let touchMoved = false;

        // ----- Mouse -----
        const mouseDown = e => {
            if (this._isClickable(e.target)) return;
            dragging = true;
            cursorPos = { x: e.clientX, y: e.clientY };
            document.addEventListener('mousemove', mouseMove);
            document.addEventListener('mouseup', mouseUp);
        };

        const mouseMove = e => {
            if (!dragging) return;
            e.preventDefault();
            this._raiseDragStartIfNeeded();
            this._performDrag(e.clientX, e.clientY, dialogEl, container, disableBoundCheck, cursorPos, pos => { cursorPos = pos; });
        };

        const mouseUp = e => {
            if (!dragging) return;
            dragging = false;
            this._raiseDragEnd();
            document.removeEventListener('mousemove', mouseMove);
            document.removeEventListener('mouseup', mouseUp);
        };

        // ----- Touch -----
        const touchStart = e => {
            if (e.touches.length !== 1) return;
            if (this._isClickable(e.target)) {
                setTimeout(() => this._simulateClick(e.target), 1);
                return;
            }
            const touch = e.touches[0];
            touchId = touch.identifier;
            cursorPos = { x: touch.clientX, y: touch.clientY };
            touchMoved = false;
            dragging = false;

            document.addEventListener('touchmove', touchMove, { passive: false });
            document.addEventListener('touchend', touchEnd);
            document.addEventListener('touchcancel', touchEnd);
        };

        const touchMove = ev => {
            const t = this._findTouchById(ev, touchId);
            if (!t) return;
            const deltaX = Math.abs(t.clientX - cursorPos.x);
            const deltaY = Math.abs(t.clientY - cursorPos.y);

            if (!touchMoved && (deltaX > this._touchMoveThreshold || deltaY > this._touchMoveThreshold)) {
                touchMoved = true;
                dragging = true;
            }
            if (touchMoved && dragging) {
                ev.preventDefault();
                this._raiseDragStartIfNeeded();
                this._performDrag(t.clientX, t.clientY, dialogEl, container, disableBoundCheck, cursorPos, pos => { cursorPos = pos; });
            }
        };

        const touchEnd = ev => {
            if (touchMoved && dragging) {
                this._raiseDragEnd();
            }
            document.removeEventListener('touchmove', touchMove);
            document.removeEventListener('touchend', touchEnd);
            document.removeEventListener('touchcancel', touchEnd);
            dragging = false;
            touchMoved = false;
            touchId = null;
        };

        // ----- Attach Events -----
        target.addEventListener('mousedown', mouseDown);
        target.addEventListener('touchstart', touchStart, { passive: true });

        this._handlers.push([target, 'mousedown', mouseDown]);
        this._handlers.push([target, 'touchstart', touchStart]);
    }

    // ---- SHARED DRAG MOVE ----
    _performDrag(clientX, clientY, dialogEl, container, disableBoundCheck, lastPos, updateCursorPos) {
        // lastPos: {x, y}, updateCursorPos: (newPos) => { ... }
        const startPos = { x: lastPos.x - clientX, y: lastPos.y - clientY };
        const bounds = {
            x: container.offsetWidth - dialogEl.offsetWidth,
            y: container === document.body
                ? window.innerHeight - dialogEl.offsetHeight
                : container.offsetHeight - dialogEl.offsetHeight
        };
        const newPos = { x: dialogEl.offsetLeft - startPos.x, y: dialogEl.offsetTop - startPos.y };
        dialogEl.style.position = 'absolute';
        if (disableBoundCheck || (newPos.x >= 0 && newPos.x <= bounds.x)) {
            dialogEl.style.left = newPos.x + 'px';
        } else if (newPos.x > bounds.x) {
            dialogEl.style.left = bounds.x + 'px';
        }
        if (disableBoundCheck || (newPos.y >= 0 && newPos.y <= bounds.y)) {
            dialogEl.style.top = newPos.y + 'px';
        } else if (newPos.y > bounds.y) {
            dialogEl.style.top = bounds.y + 'px';
        }
        if (updateCursorPos) updateCursorPos({ x: clientX, y: clientY });
        this.raiseDialogEvent('OnDragging');
    }

    // -- Util: Check if element should not start drag --
    _isClickable(el) {
        return el.closest('button, [role="button"], a, input, textarea, select, [tabindex]:not([tabindex="-1"])');
    }

    // -- Util: Simulate click for iOS/Safari workaround --
    _simulateClick(el) {
        const evt = new MouseEvent('click', { bubbles: true, cancelable: true, view: window });
        el.dispatchEvent(evt);
    }

    // -- Util: Find correct touch object by identifier --
    _findTouchById(ev, id) {
        if (!ev.touches || ev.touches.length === 0) return null;
        for (const t of ev.touches) if (t.identifier === id) return t;
        return ev.touches[0]; // fallback
    }

    // -- Helper: Raise drag events only once at start/end --
    _raiseDragStartIfNeeded() {
        if (this._didDragStart) return;
        this._didDragStart = true;
        this.raiseDialogEvent('OnDragStart');
    }
    _raiseDragEnd() {
        this._didDragStart = false;
        this.raiseDialogEvent('OnDragEnd');
        this.setRelativeIf && this.setRelativeIf();
    }

    // =========================
    // SNAP-MODE & OTHER EVENTS:
    // =========================

    toggleSnap(direction) {
        if (this.snappedTo === direction) {
            if (this._lastSnap) {
                this._doSnap(this._lastSnap, this.animateSnap);
                this._lastSnap = null;
            } else {
                this.unsnap(this.animateSnap);
            }
        } else {
            this._lastSnap = this.snappedTo;
            this.snap(direction);
        }
    }
    isSnapped() { return this.snappedTo !== null; }
    snap(direction) { this._doSnap(direction, this.animateSnap); }
    unsnap(animate) {
        if (this.snappedTo) this._unsnap(animate ?? this.animateSnap);
    }
    _isMinimizable() { return this.options.minimizeButton; }

    _hidePreview() {
        const p = this._preview;
        if (!p) return;
        p.style.transform = 'scale(0)';
    }
    _createPreview(container) {
        if (this._preview) return;
        const p = document.createElement('div');
        p.className = this._snapPreviewClassName;
        p.style.height = 0;
        p.style.width = 0;
        container.appendChild(p);
        this._preview = p;
    }
    _attachResizeSnap() {
        if (this.options.resizeable) {
            this.on('OnResizing', this._onResize);
            this.on('OnResized', this._onResized);
        }
    }
    _onResize(dialogId, dialog, rect) { }
    _onResized(dialogId, dialog, rect) { }

    _attachMouseSnap() {
        const hdr = this.dialogHeader || this.dialog;
        hdr.style.cursor = 'move';
        const down = e => {
            if (this._isClickable(e.target)) return;
            e.preventDefault();
            this._startSnapDrag(e.clientX, e.clientY);
            const onMM = this._onMouseMoveSnap.bind(this);
            const onMU = this._onMouseUpSnap.bind(this);
            document.addEventListener('mousemove', onMM);
            document.addEventListener('mouseup', onMU);
            this._handlers.push([document, 'mousemove', onMM], [document, 'mouseup', onMU]);
        };
        hdr.addEventListener('mousedown', down);
        this._handlers.push([hdr, 'mousedown', down]);
    }

    _attachTouchSnap() {
        const hdr = this.dialogHeader || this.dialog;
        let touchId = null, touchMoved = false, dragging = false;
        let startX = 0, startY = 0;

        const touchStart = e => {
            if (e.touches.length !== 1) return;
            if (this._isClickable(e.target)) {
                setTimeout(() => this._simulateClick(e.target), 1);
                return;
            }
            const touch = e.touches[0];
            touchId = touch.identifier;
            startX = touch.clientX;
            startY = touch.clientY;
            touchMoved = false;
            dragging = false;

            document.addEventListener('touchmove', touchMove, { passive: false });
            document.addEventListener('touchend', touchEnd);
            document.addEventListener('touchcancel', touchEnd);
        };

        const touchMove = ev => {
            const t = this._findTouchById(ev, touchId);
            if (!t) return;
            const deltaX = Math.abs(t.clientX - startX);
            const deltaY = Math.abs(t.clientY - startY);

            if (!touchMoved && (deltaX > this._touchMoveThreshold || deltaY > this._touchMoveThreshold)) {
                touchMoved = true;
                dragging = true;
                this._startSnapDrag(startX, startY);
            }
            if (touchMoved && dragging) {
                ev.preventDefault();
                this._onMoveSnap(t.clientX, t.clientY);
            }
        };

        const touchEnd = ev => {
            if (touchMoved && dragging) {
                this._onEndSnap();
            }
            document.removeEventListener('touchmove', touchMove);
            document.removeEventListener('touchend', touchEnd);
            document.removeEventListener('touchcancel', touchEnd);
            dragging = false;
            touchMoved = false;
            touchId = null;
        };

        hdr.addEventListener('touchstart', touchStart, { passive: true });
        this._handlers.push([hdr, 'touchstart', touchStart]);
    }

    _startSnapDrag(clientX, clientY) {
        this.raiseDialogEvent('OnDragStart');
        if (!this.snappedTo) this._captureState();
        this._isDragging = true;
        this._hasMoved = false;
        this._pendingZone = null;
        this._startX = clientX;
        this._startY = clientY;
        this._origX = this.dialog.offsetLeft;
        this._origY = this.dialog.offsetTop;
    }

    _onMouseMoveSnap(e) {
        if (!this._isDragging) return;
        this._onMoveSnap(e.clientX, e.clientY);
    }

    _onMoveSnap(clientX, clientY) {
        this.raiseDialogEvent('OnDragging');
        const x = clientX, y = clientY;
        const W = window.innerWidth, H = window.innerHeight;
        if (!this._hasMoved && this.snappedTo) {
            this._unsnap(false);
        }
        this._hasMoved = true;
        const D = MudExDialogDragHandler.Direction;
        let zone = null;

        // Zuerst Ecken checken
        if (x <= this._threshold && y <= this._thresholdTopHalf) zone = D.TOP_LEFT;
        else if (x >= W - this._threshold && y <= this._thresholdTopHalf) zone = D.TOP_RIGHT;
        else if (x <= this._threshold && y >= H - this._thresholdTopHalf) zone = D.BOTTOM_LEFT;
        else if (x >= W - this._threshold && y >= H - this._thresholdTopHalf) zone = D.BOTTOM_RIGHT;
        // Dann Kanten checken
        else if (y <= this._threshold) zone = D.TOP;
        else if (y >= H - this._threshold) zone = D.BOTTOM;
        else if (x <= this._threshold) zone = D.LEFT;
        else if (x >= W - this._threshold) zone = D.RIGHT;

        if (!zone) {
            const dx = x - this._startX, dy = y - this._startY;
            Object.assign(this.dialog.style, {
                transition: 'none',
                position: 'absolute',
                left: this._origX + dx + 'px',
                top: this._origY + dy + 'px'
            });
            this._hidePreview();
            this._pendingZone = null;
            return;
        }

        const r = this._calcRect(zone, W, H);
        const offsetX = x - r.x;
        const offsetY = y - r.y;

        Object.assign(this._preview.style, {
            display: 'block',
            left: `${r.x}px`,
            top: `${r.y}px`,
            width: `${r.w}px`,
            height: `${r.h}px`,
            transformOrigin: `${offsetX}px ${offsetY}px`,
            transform: 'scale(1)'
        });

        this._pendingZone = zone;
    }

    _onMouseUpSnap() {
        if (!this._isDragging) return;
        this._onEndSnap();
    }

    _onEndSnap() {
        this.raiseDialogEvent('OnDragEnd');
        this._isDragging = false;
        if (this._pendingZone) {
            this._doSnap(this._pendingZone, this.animateSnap);
        } else {
            if (!this.snappedTo) this._captureState();
        }
        this._hidePreview();
    }

    _attachKeySnap() {
        const kd = e => {
            if (!e.ctrlKey) return;
            let dir = null;
            const D = MudExDialogDragHandler.Direction;
            switch (e.key) {
                case 'ArrowLeft': dir = D.LEFT; break;
                case 'ArrowRight': dir = D.RIGHT; break;
                case 'ArrowUp': dir = D.TOP; break;
                case 'ArrowDown': dir = D.BOTTOM; break;
                default: return;
            }
            e.preventDefault();
            this._handleKeySnap(dir);
        };
        window.addEventListener('keydown', kd, true);
        this._handlers.push([window, 'keydown', kd, true]);
    }

    _handleKeySnap(dir) {
        const D = MudExDialogDragHandler.Direction;
        const cur = this.snappedTo;
        const snap = z => this._doSnap(z, this.animateSnap);
        const unsnap = () => this._unsnap(this.animateSnap);
        if (!cur) return snap(dir);

        if (cur === D.RIGHT) {
            if (dir === D.RIGHT) return snap(D.LEFT);
            if (dir === D.LEFT) return unsnap();
            if (dir === D.TOP) return snap(D.TOP_RIGHT);
            if (dir === D.BOTTOM) return snap(D.BOTTOM_RIGHT);
        }
        if (cur === D.TOP_RIGHT) {
            if (dir === D.TOP) return snap(D.TOP);
            if (dir === D.LEFT) return snap(D.TOP_LEFT);
            if (dir === D.RIGHT) return snap(D.RIGHT);
            if (dir === D.BOTTOM) return snap(D.BOTTOM_RIGHT);
        }
        if (cur === D.BOTTOM_RIGHT) {
            if (dir === D.TOP) return snap(D.TOP_RIGHT);
            if (dir === D.LEFT) return snap(D.BOTTOM_LEFT);
            if (dir === D.RIGHT) return snap(D.RIGHT);
            if (dir === D.BOTTOM) return snap(D.BOTTOM);
        }
        if (cur === D.LEFT) {
            if (dir === D.LEFT) return snap(D.RIGHT);
            if (dir === D.RIGHT) return unsnap();
            if (dir === D.TOP) return snap(D.TOP_LEFT);
            if (dir === D.BOTTOM) return snap(D.BOTTOM_LEFT);
        }
        if (cur === D.TOP_LEFT) {
            if (dir === D.TOP) return snap(D.TOP);
            if (dir === D.RIGHT) return snap(D.TOP_RIGHT);
            if (dir === D.LEFT) return snap(D.LEFT);
            if (dir === D.BOTTOM) return snap(D.BOTTOM_LEFT);
        }
        if (cur === D.BOTTOM_LEFT) {
            if (dir === D.TOP) return snap(D.TOP_LEFT);
            if (dir === D.RIGHT) return snap(D.BOTTOM_RIGHT);
            if (dir === D.LEFT) return snap(D.LEFT);
            if (dir === D.BOTTOM) return snap(D.BOTTOM);
        }
        if (cur === D.TOP) {
            if (dir === D.TOP) return snap(D.TOP_HALF);
            if (dir === D.LEFT || dir === D.RIGHT) return snap(dir);
            if (dir === D.BOTTOM) return unsnap();
        }
        if (cur === D.TOP_HALF) {
            if (dir === D.RIGHT) return snap(D.TOP_RIGHT);
            if (dir === D.LEFT) return snap(D.TOP_LEFT);
            if (dir === D.TOP) return snap(D.TOP);
            if (dir === D.LEFT || dir === D.RIGHT) return snap(dir);
            if (dir === D.BOTTOM) return unsnap();
        }
        if (cur === D.BOTTOM) {
            if (dir === D.RIGHT) return snap(D.BOTTOM_RIGHT);
            if (dir === D.LEFT) return snap(D.BOTTOM_LEFT);
            if (dir === D.BOTTOM) {
                return this._isMinimizable()
                    ? this.getHandler(MudExDialogPositionHandler).minimize()
                    : snap(D.TOP);
            }
            return unsnap();
        }
    }

    _doSnap(zone, animate) {
        this.removeSizeConstraintsIf && this.removeSizeConstraintsIf();
        if (!this._preSnapState) this._captureState();
        this.raiseDialogEvent('OnSnapStart', { position: zone });
        const r = this._calcRect(zone, window.innerWidth, window.innerHeight);
        this._applyRect(r, animate);
        this.snappedTo = zone;
        this.raiseDialogEvent('OnSnap', { position: zone });
        this.raiseDialogEvent('OnSnapEnd', { position: zone });
        setTimeout(() => { this.dialog.style.transition = 'none'; }, this.snapAnimationDuration);
    }

    _unsnap(animate) {
        if (!this._preSnapState) return;
        this.raiseDialogEvent('OnSnapStart', { position: null });
        const s = this._preSnapState;
        this._applyRect({ x: s.x, y: s.y, w: s.width, h: s.height }, animate);
        this.snappedTo = null;
        this._preSnapState = null;
        this.raiseDialogEvent('OnSnapEnd', { position: null });
        this.restoreSizeConstraintsIf && this.restoreSizeConstraintsIf();
        setTimeout(() => { this.dialog.style.transition = 'none'; }, this.snapAnimationDuration);
    }

    _captureState() {
        this._preSnapState = {
            x: this.dialog.offsetLeft,
            y: this.dialog.offsetTop,
            width: this.dialog.offsetWidth,
            height: this.dialog.offsetHeight
        };
    }

    _calcRect(zone, W, H) {
        const D = MudExDialogDragHandler.Direction;
        const halfW = Math.floor(W / 2), halfH = Math.floor(H / 2);
        switch (zone) {
            case D.TOP: return { x: 0, y: 0, w: W, h: H };
            case D.TOP_HALF: return { x: 0, y: 0, w: W, h: halfH };
            case D.BOTTOM: return { x: 0, y: halfH, w: W, h: halfH };
            case D.LEFT: return { x: 0, y: 0, w: halfW, h: H };
            case D.RIGHT: return { x: halfW, y: 0, w: halfW, h: H };
            case D.TOP_LEFT: return { x: 0, y: 0, w: halfW, h: halfH };
            case D.TOP_RIGHT: return { x: halfW, y: 0, w: halfW, h: halfH };
            case D.BOTTOM_LEFT: return { x: 0, y: halfH, w: halfW, h: halfH };
            case D.BOTTOM_RIGHT: return { x: halfW, y: halfH, w: halfW, h: halfH };
            default: return { x: 0, y: 0, w: W, h: H };
        }
    }

    _applyRect({ x, y, w, h }, animate) {
        const d = this.dialog;
        d.style.transition = animate ? this._transition : 'none';
        Object.assign(d.style, { position: 'absolute', left: x + 'px', top: y + 'px', width: w + 'px', height: h + 'px' });
    }

    _attachResizeHandler() {
        const onR = () => {
            if (!this.snappedTo) return;
            const r = this._calcRect(this.snappedTo, window.innerWidth, window.innerHeight);
            Object.assign(this.dialog.style, { left: r.x + 'px', top: r.y + 'px', width: r.w + 'px', height: r.h + 'px' });
        };
        window.addEventListener('resize', onR);
        this._handlers.push([window, 'resize', onR]);
    }

    _cleanupHandlers() {
        if (this._preview) { this._preview.remove(); this._preview = null; }
        this._handlers.forEach(([t, e, fn, opt]) => t.removeEventListener(e, fn, opt));
        this._handlers = [];
        this.snappedTo = null;
        this._preSnapState = null;
        this._isDragging = false;
        this._pendingZone = null;
        this._hasMoved = false;
        if (this.options.resizeable) {
            this.un('OnResizing', this._onResize);
            this.un('OnResized', this._onResized);
        }
    }

    dispose() {
        this._cleanupHandlers();
        super.dispose();
    }
}

window.MudExDialogDragHandler = MudExDialogDragHandler;

class MudExDialogFinder {
    constructor(options) {
        this.options = options;
        this.mudDialogSelector = options.mudDialogSelector || '.mud-dialog:not([data-mud-extended=true])';
    }

    findDialog() {
        return Array.from(document.querySelectorAll(this.mudDialogSelector)).find(d => !d.__extended);
    }

    observeDialog(callback) {
        const observer = new MutationObserver((mutations) => {
            const dialog = this.findDialog();
            if (dialog) {
                const addedDialogMutation = mutations.find(mutation => mutation.addedNodes[0] === dialog);

                if (addedDialogMutation) {
                    observer.disconnect();
                    callback(dialog);
                }
            }
        });

        observer.observe(document, { characterData: true, childList: true, subtree: true });
    }
}

window.MudExDialogFinder = MudExDialogFinder;
class MudExDialogHandler extends MudExDialogHandlerBase {
    static opened = 0;

    // A dialog closed above one that never had the focus leaves it outside: the newest modal dialog still open gets it.
    static refocusOnClose(container) {
        const observer = new MutationObserver(() => {
            if (container.isConnected) return;
            observer.disconnect();
            // Later than MudBlazor, which may restore the focus itself.
            setTimeout(() => {
                if (document.activeElement?.closest('.mud-dialog, .mud-dialog-container')) return;
                const top = Array.from(document.querySelectorAll('.mud-dialog-container'))
                    .filter(c => c.__mudExOrder && c.getAttribute('data-modal') !== 'false')
                    .sort((a, b) => a.__mudExOrder - b.__mudExOrder)
                    .pop();
                const dialog = top?.querySelector('.mud-dialog');
                if (!dialog) return;
                // What the person had last, else the auto focus element, else the dialog itself:
                // a button disabled or hidden meanwhile takes no focus.
                for (const target of [top.__mudExLastFocus, top.__mudExFocus, dialog]) {
                    if (target === dialog && !dialog.hasAttribute('tabindex')) dialog.setAttribute('tabindex', '-1');
                    if (target && top.contains(target)) target.focus({ preventScroll: true });
                    if (top.contains(document.activeElement)) return;
                }
            }, 100);
        });
        observer.observe(document.body, { childList: true, subtree: true });
    }

    handle(dialog) {
        setTimeout(() => {
            super.handle(dialog);
            // The container is read now, a non-modal dialog leaves it when its animation ends.
            const own = [dialog, dialog.closest('.mud-dialog-container')].filter(Boolean);
            const order = dialog.__mudExOrder ?? ++MudExDialogHandler.opened;
            own.forEach(element => {
                element.__mudExOrder = order;
                element.addEventListener('focusin', e => element.__mudExLastFocus = e.target);
            });
            if (own.length > 1 && this.options.modal) MudExDialogHandler.refocusOnClose(own[1]);
            setTimeout(() => {
                dialog.classList.remove('mud-ex-dialog-initial');
                // The animations exist from here on (the dialog was display none before), combine them before the first frame shows.
                MudExDialogAnimationHandler.composeAnimations(dialog);
                // Focus already now, so Escape works while the dialog animates. The marks stay for the focus at the end.
                if (this.options.modal && this.options.animations?.length) {
                    window.MudBlazorExtensions.focusAllAutoFocusElements(own, true);
                }
            }, 50);
            dialog.__extended = true;
            dialog.setAttribute('data-mud-extended', true);
            dialog.classList.add('mud-ex-dialog');
            this.handleAll(dialog);           
            this.awaitAnimation(() => {
                window.MudBlazorExtensions.focusAllAutoFocusElements(own);
            });
            if (this.onDone) this.onDone();
        }, 50);
    }
}

window.MudExDialogHandler = MudExDialogHandler;
class MudExDialogNoModalHandler extends MudExDialogHandlerBase {

    static handled = [];

    handle(dialog) {
        super.handle(dialog);

        if (!this.options.modal) {
            this._updateHandledDialogs(dialog);

            this.appOrBody = this.dialogContainerReference.parentElement;
            this._modifyDialogAppearance();

            this.dialog.onmousedown = this._handleDialogMouseDown.bind(this);

            this.observer = new MutationObserver(this._checkMutationsForRemove.bind(this));
            this.observer.observe(this.appOrBody, { childList: true });
        }
    }

    _updateHandledDialogs(dialog) {
        const index = MudExDialogNoModalHandler.handled.findIndex(h => h.id === dialog.id);
        if (index !== -1) {
            MudExDialogNoModalHandler.handled.splice(index, 1);
        }

        MudExDialogNoModalHandler.handled.push({
            id: this.dialog.id,
            dialog: this.dialog,
            options: this.options,
            dotNet: this.dotNet
        });
    }

    _modifyDialogAppearance() {
        this.changeCls();
        this.awaitAnimation(() => {
            this.dialog.style['animation-duration'] = '0s';
            MudExDomHelper.toAbsolute(this.dialog, !this.options.customSize);
            this.appOrBody.insertBefore(this.dialog, this.appOrBody.firstChild);
            Object.assign(this.dialogContainerReference.style, {
                display: 'none',
                height: '2px',
                width: '2px'
            });
        });
    }

    _handleDialogMouseDown(e) {
        if (!this.dialogHeader || !Array.from(this.dialogHeader.querySelectorAll('button')).some(b => MudExEventHelper.isWithin(e, b))) {
            MudExDialogNoModalHandler.bringToFront(this.dialog);
        }
    }

    reInitOtherDialogs() {
        const dialogsToReInit = Array.from(document.querySelectorAll('.mud-ex-dialog-initial'))
            .filter(d => d.getAttribute('data-mud-extended') !== 'true');

        dialogsToReInit.forEach(this.reInitDialog.bind(this));
    }

    reInitDialog(d) {
        const dialogInfo = MudExDialogNoModalHandler.handled.find(h => h.id === d.id);
        if (dialogInfo) {
            const currentStyle = d.style;
            const savedPosition = {
                top: currentStyle.top,
                left: currentStyle.left,
                width: currentStyle.width,
                height: currentStyle.height,
                position: currentStyle.position
            };
            d.style.display = 'none';

            const handleInfo = { ...dialogInfo, options: { ...dialogInfo.options, animations: null } };
            const index = MudExDialogNoModalHandler.handled.indexOf(dialogInfo);
            MudExDialogNoModalHandler.handled.splice(index, 1);

            const handler = new MudExDialogHandler(handleInfo.options, handleInfo.dotNet, handleInfo.dotNetService, handleInfo.onDone);
            handler.handle(d);

            d.style.display = 'block';
            Object.assign(d.style, savedPosition);
        }
    }

    _checkMutationsForRemove(mutationsList) {
        for (const mutation of mutationsList) {
            if (mutation.type === 'childList') {
                for (const removedNode of mutation.removedNodes) {
                    if (removedNode === this.dialogContainerReference) {
                        this.observer.disconnect();

                        const index = MudExDialogNoModalHandler.handled.findIndex(h => h.id === this.dialog.id);
                        if (index !== -1) {
                            MudExDialogNoModalHandler.handled.splice(index, 1);
                        }
                        // this.dotNetService.invokeMethodAsync('HandleNonModalClose', this.dialog.id, this.dotNet);
                        this.dialog.remove();
                        this.reInitOtherDialogs();
                        break;
                    }
                }
            }
        }
    }

    changeCls() {
        this.dialog.classList.add('mudex-dialog-no-modal');
        // MudBlazor gives every .mud-dialog z-index 1402, which is meant to be read inside its
        // container (1400) and is harmless there. A non-modal dialog is moved into the body, where
        // that value competes with the containers themselves and would cover a modal dialog opened
        // later (#204). At container level document order decides instead, and non-modal dialogs are
        // inserted in front of every container.
        this.dialog.style.setProperty('z-index', 'var(--mud-zindex-dialog)');
        this.dialogContainerReference.classList.add('mudex-dialog-ref-no-modal');
        this.dialogContainerReference.setAttribute('data-modal', false);
        this.dialogContainerReference.setAttribute('data-dialog-id', this.dialog.id);
        this.dialogOverlay.remove();
    }

    static bringToFront(targetDlg, animate) {
        const allDialogs = this.getAllNonModalDialogs();
        if (targetDlg) {
            const app = targetDlg.parentElement;            
            //const targetRef = MudExDialogNoModalHandler.getDialogReference(targetDlg);
            const lastDialog = allDialogs[allDialogs.length - 1];
            if (lastDialog && targetDlg && targetDlg !== lastDialog) {
                //const lastDialogRef = MudExDialogNoModalHandler.getDialogReference(lastDialog);
                app.insertBefore(targetDlg, lastDialog.nextSibling);                
            }
        }
    }

    static getDialogReference(dialog) {
        return MudExDialogNoModalHandler.getAllDialogReferences().filter(r => r && r.getAttribute('data-dialog-id') === dialog.id)[0] || dialog.parentElement;
    }

    static getAllDialogReferences() {
        return Array.from(document.querySelectorAll('.mud-dialog-container')).filter(c => c.getAttribute('data-modal') === 'false');
    }

    static getAllNonModalDialogs() {
        return Array.from(document.querySelectorAll('.mudex-dialog-no-modal'));
    }
}

window.MudExDialogNoModalHandler = MudExDialogNoModalHandler;

class MudExDialogPositionHandler extends MudExDialogHandlerBase {

    handle(dialog) {
        super.handle(dialog);        
        if (this.options.showAtCursor) {
            this.moveElementToMousePosition(dialog);
        } else if (this.options.customPosition) {
            this.dialog.style.position = 'absolute';
            this.dialog.style.left = this.options.customPosition.left.cssValue;
            this.dialog.style.top = this.options.customPosition.top.cssValue;
        }
                
        if (this.options.fullWidth && this.options.disableSizeMarginX) {
            this.dialog.classList.remove('mud-dialog-width-full');
            this.dialog.classList.add('mud-dialog-width-full-no-margin');
            if (this.dialog.classList.contains('mud-dialog-width-false')) {
                this.dialog.classList.remove('mud-dialog-width-false');
            }
        }
    }
    

    minimize() {
        let targetElement = document.querySelector(`.mud-ex-task-bar-item-for-${this.dialog.id}`);
        this.moveToElement(this.dialog, targetElement, () => {
            this.dialog.style.visibility = 'hidden';            
        }); 
    }


    moveToElement(sourceElement, targetElement, callback) {
        
        // Get the bounding client rectangles of the target element and the dialog
        var targetRect = targetElement.getBoundingClientRect();
        var dialogRect = sourceElement.getBoundingClientRect();

        // Calculate the scaling factors for width and height
        var scaleX = targetRect.width / dialogRect.width;
        var scaleY = targetRect.height / dialogRect.height;

        // Calculate the translation distances for X and Y
        var translateX = targetRect.left - dialogRect.left;
        var translateY = targetRect.top - dialogRect.top;

        var lastDuration = sourceElement.style['animation-duration'];
        sourceElement.style['animation-duration'] = '.3s';
        // Apply the transformation using the calculated scaling factors and translation distances
        sourceElement.style.transform = `translate(${translateX}px, ${translateY}px) scale(${scaleX}, ${scaleY})`;
        sourceElement.style.transition = 'transform 0.3s ease-in-out';

        // Remove the transition after the animation is done
        setTimeout(() => {
            sourceElement.style.removeProperty('transform');
            sourceElement.style.removeProperty('transition');
            sourceElement.style['animation-duration'] = lastDuration;
            if (callback) callback();
        }, 300);

    }

    restore() {
        this.dialog.style.visibility = 'visible';
    }


    maximize() {
        var handler = this.getHandler(MudExDialogDragHandler);
        handler.toggleSnap(MudExDialogDragHandler.Direction.TOP);
    }
    
    moveElementToMousePosition(element) {
        var e = MudBlazorExtensions.getCurrentMousePosition();
        var x = e.clientX;
        var y = e.clientY;
        var origin = this.options.cursorPositionOriginName.split('-');

        var maxWidthFalseOrLargest = this.options.maxWidth === 6 || this.options.maxWidth === 4; // 4=xxl 6=false
        setTimeout(() => {
            if (!this.options.fullWidth || !maxWidthFalseOrLargest) {
                if (origin[1] === 'left') {
                    element.style.left = x + 'px';
                } else if (origin[1] === 'right') {
                    element.style.left = (x - element.offsetWidth) + 'px';
                } else if (origin[1] === 'center') {
                    element.style.left = (x - element.offsetWidth / 2) + 'px';
                }
            }
            if (!this.options.fullHeight) {
                if (origin[0] === 'top') {
                    element.style.top = y + 'px';
                } else if (origin[0] === 'bottom') {
                    element.style.top = (y - element.offsetHeight) + 'px';
                } else if (origin[0] === 'center') {
                    element.style.top = (y - element.offsetHeight / 2) + 'px';
                }
            }
            MudExDomHelper.ensureElementIsInScreenBounds(element);
        }, 50);

    }
}


window.MudExDialogPositionHandler = MudExDialogPositionHandler;
class MudExDialogResizeHandler extends MudExDialogHandlerBase {

    handle(dialog) {
        this.resizeTimeout = null;
        this.resizedSometimes = false;
        super.handle(dialog);
        this.dialog = dialog;

        // Mouse events
        this.dialog.addEventListener('mousedown', this.onMouseDown.bind(this));
        this.dialog.addEventListener('mouseup', this.onMouseUp.bind(this));

        // Touch events
        //this.dialog.addEventListener('touchstart', this.onTouchStart.bind(this));
        //this.dialog.addEventListener('touchend', this.onTouchEnd.bind(this));
        //this.dialog.addEventListener('touchcancel', this.onTouchEnd.bind(this));


        this.resizeObserver = new ResizeObserver(entries => {
            for (let entry of entries) {
                if (entry.target === this.dialog) {
                    if (!this.isInternalHandler()) {
                        if (!this.resizedSometimes && (this.mouseDown || this.touchDown)) {
                            this.resizedSometimes = true;
                            this.setBounds();
                        }
                        this.raiseDialogEvent('OnResizing');
                        this.debounceResizeCompleted();
                    }
                }
            }
        });
        this.awaitAnimation(() => this.checkResizeable());
    }

    onMouseUp() {
        this.mouseDown = false;
    }

    onMouseDown() {
        this.mouseDown = true;
    }

    onTouchStart(event) {
        this.touchDown = true;
        // No Multitouch
        if (event.touches.length === 1) {
            event.preventDefault();
        }
    }

    onTouchEnd() {
        this.touchDown = false;
    }

    debounceResizeCompleted() {
        if (this.resizeTimeout) {
            clearTimeout(this.resizeTimeout);
        }
        this.resizeTimeout = setTimeout(() => {
            this.setRelativeIf();
            this.raiseDialogEvent('OnResized');
        }, 500); // debounce
    }

    checkResizeable() {
        MudExDomHelper.toAbsolute(this.dialog, false);
        this.setRelativeIf();
        if (this.options.resizeable) {
            this.resizeObserver.observe(this.dialog);
            this.dialog.style['resize'] = 'both';
            this.dialog.style['overflow'] = 'auto';

            this.dialog.style['touch-action'] = 'manipulation';
        }
    }

    setBounds() {
        if (!this.options.keepMaxSizeConstraints) {
            if (!this.dialog.style.maxWidth)
                this.dialog.style.maxWidth = this.dialog.style.maxWidth || window.innerWidth + 'px';
            if (!this.dialog.style.maxHeight)
                this.dialog.style.maxHeight = this.dialog.style.maxHeight || window.innerHeight + 'px';
        }
        if (!this.dialog.style.minWidth)
            this.dialog.style.minWidth = this.dialog.style.minWidth || '150px';
        if (!this.dialog.style.minHeight)
            this.dialog.style.minHeight = this.dialog.style.minHeight || '150px';
    }

    dispose() {
        if (this.resizeObserver) {
            this.resizeObserver.unobserve(this.dialog);
        }
        if (this.resizeTimeout) {
            clearTimeout(this.resizeTimeout);
        }

        this.dialog.removeEventListener('mousedown', this.onMouseDown);
        this.dialog.removeEventListener('mouseup', this.onMouseUp);

        //this.dialog.removeEventListener('touchstart', this.onTouchStart);
        //this.dialog.removeEventListener('touchend', this.onTouchEnd);
        //this.dialog.removeEventListener('touchcancel', this.onTouchEnd);
    }
}

window.MudExDialogResizeHandler = MudExDialogResizeHandler;
class MudBlazorExtensionHelper {
    constructor(options, dotNet, dotNetService, onDone) {
        this.dialogFinder = new MudExDialogFinder(options);        
        this.dialogHandler = new MudExDialogHandler(options, dotNet, dotNetService, onDone);
    }

    init() {
        const dialog = this.dialogFinder.findDialog();
        if (dialog) {
            this.dialogHandler.handle(dialog);
        } else {
            this.dialogFinder.observeDialog(dialog => this.dialogHandler.handle(dialog));
        }
    }
}



window.MudBlazorExtensionHelper = MudBlazorExtensionHelper;


window.MudBlazorExtensions = {
    helper: null,
    currentMouseArgs: null,

    __bindEvents: function () {
        var onMouseUpdate = function(e) {
            window.MudBlazorExtensions.currentMouseArgs = e;
        }
        document.addEventListener('mousemove', onMouseUpdate, false);
        document.addEventListener('mouseenter', onMouseUpdate, false);
    },
    
    getCurrentMousePosition: function() {
        return window.MudBlazorExtensions.currentMouseArgs;
    },

    setNextDialogOptions: function (options, dotNet, dotNetService) {
        new MudBlazorExtensionHelper(options, dotNet, dotNetService, () => {
            MudBlazorExtensions.helper = null;
            delete MudBlazorExtensions.helper;
        }).init();
    },

    addCss: function (cssContent) {
        var css = cssContent,
            head = document.head || document.getElementsByTagName('head')[0],
            style = document.createElement('style');

        head.appendChild(style);

        style.type = 'text/css';
        if (style.styleSheet) {
            // This is required for IE8 and below.
            style.styleSheet.cssText = css;
        } else {
            style.appendChild(document.createTextNode(css));
        }
    },

    openWindowAndPostMessage: function(url, message) {
        var newWindow = window.open(url);
        newWindow.onload = function () {            
            newWindow.postMessage(message, url);
        };
    },

    downloadFile(options) {
        var fileUrl = options.url || "data:" + options.mimeType + ";base64," + options.base64String;
        fetch(fileUrl)
            .then(response => response.blob())
            .then(blob => {
                var link = window.document.createElement("a");
                //link.href = window.URL.createObjectURL(blob, { type: options.mimeType });
                link.href = window.URL.createObjectURL(blob);
                link.download = options.fileName;
                document.body.appendChild(link);
                link.click();
                document.body.removeChild(link);
            });
    },

    async saveFileAs(options) {
        var fileUrl = options.url || "data:" + options.mimeType + ";base64," + options.base64String;
        var response = await fetch(fileUrl);
        var blob = await response.blob();

        if (window.showSaveFilePicker) {
            try {
                var ext = options.fileName ? options.fileName.split('.').pop() : '';
                var pickerOpts = {
                    suggestedName: options.fileName || 'download',
                    types: []
                };
                if (ext && options.mimeType) {
                    pickerOpts.types.push({
                        description: ext.toUpperCase() + ' file',
                        accept: { [options.mimeType]: ['.' + ext] }
                    });
                }
                var handle = await window.showSaveFilePicker(pickerOpts);
                var writable = await handle.createWritable();
                await writable.write(blob);
                await writable.close();
                return true;
            } catch (e) {
                if (e.name === 'AbortError') {
                    return false;
                }
                throw e;
            }
        } else {
            // Fallback to regular download if File System Access API is not supported
            this.downloadFile(options);
            return true;
        }
    },

    attachDialog(dialogId) {
        if (dialogId) {
            let dialog = document.getElementById(dialogId);            
            if (dialog) {
                let titleCmp = dialog.querySelector('.mud-dialog-title');
                let iconCmp = null;
                if (titleCmp) {
                    const svgElements = titleCmp.querySelectorAll('svg');
                    const filteredSvgElements = Array.from(svgElements).filter(c => !c.parentElement.classList.contains('mud-ex-dialog-header-actions'));

                    if (filteredSvgElements.length > 0) {
                        iconCmp = filteredSvgElements[0];
                    }
                }

                const res = {
                    title: titleCmp ? titleCmp.innerText : 'Unnamed window',
                    icon: iconCmp ? iconCmp.innerHTML : ''
                }
                return res;
            }
        }
        return null;
    },

    closeDialogAnimated(dialogId, checkOptions) {
        if (dialogId) {            
            let dialog = document.getElementById(dialogId);
            if (!checkOptions || dialog.options?.animateClose) {
                return MudExDialogAnimationHandler.playCloseAnimation(dialog);
            }
        }
        return Promise.resolve();
    },

    getElement(selector) {
        return document.querySelector(selector);
    },

    showDialog(dialogId) {
        if (dialogId) { 
            let dialog = document.getElementById(dialogId);
            if (dialog) {
                dialog.style.visibility = 'visible';
                MudExDialogNoModalHandler.bringToFront(dialog, true);
            }
        }
    },

    // own: the elements of one dialog, without it every marked element is focused.
    // early: the dialog still animates, keep the marks and do not scroll to the element.
    focusAllAutoFocusElements: function (own, early) {
        const elements = Array.from(document.querySelectorAll('[data-auto-focus="true"]'))
            .filter(element => !own || own.some(o => o.contains(element)));
        // Never take the focus away from a dialog opened later.
        const active = document.activeElement;
        const focusedDialog = active?.closest('.mud-dialog, .mud-dialog-container');
        const isBelow = focusedDialog?.__mudExOrder > own?.[0].__mudExOrder;
        // The focus may already be where it belongs: focusing again would blur the input. The focus trap root
        // around a marked input does not count, it still has to hand the focus on.
        // A popover counts only for a dialog that had the focus already, it may be anybody's.
        const keep = own && (own.some(o => o.contains(active))
                || (active?.closest('.mud-popover') && own.some(o => o.__mudExLastFocus)))
            && !elements.some(e => e !== active && active.contains(e));
        elements.forEach(element => {
            try {
                // Remembered for the moment a dialog above closes.
                own?.forEach(o => o.__mudExFocus = element);
                if (!early) element.removeAttribute('data-auto-focus');
                if (!isBelow && !keep) (window.__originalBlazorFocusMethod || window.Blazor._internal.domWrapper.focus)(element, early);
            } catch (e) {}
        });
        // Focused early without scrolling, so an input below the fold is still out of sight.
        if (!early && keep && elements.includes(active)) active.scrollIntoView({ block: 'nearest' });
    }


};

window.MudBlazorExtensions.__bindEvents();

(function () {
    if (window.__originalBlazorFocusMethod)
        return;
    window.__originalBlazorFocusMethod = window.Blazor._internal.domWrapper.focus;
    Blazor._internal.domWrapper.focus = function (element, preventScroll) {
        if (element) {
            try {
                element.setAttribute('data-auto-focus', 'true');
                window.__originalBlazorFocusMethod(element, preventScroll);
            } catch (e) {
            }
        }
    };
})();

