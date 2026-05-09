/**
 * voiceRealtime.js - Browser audio capture and playback for Azure OpenAI Realtime
 * 
 * This module handles:
 * - Microphone access via Web Audio API (getUserMedia)
 * - Audio capture in PCM16 format at 24kHz
 * - Audio playback of AI responses
 * - Communication with Blazor via JS Interop
 * 
 * Usage from Blazor:
 *   await JSRuntime.InvokeVoidAsync("voiceRealtime.start", dotNetRef);
 *   await JSRuntime.InvokeVoidAsync("voiceRealtime.stop");
 *   await JSRuntime.InvokeVoidAsync("voiceRealtime.playAudio", base64Audio);
 * 
 * Future: Consider migrating to SignalR Hub if latency issues occur.
 */

window.voiceRealtime = (function () {
    // Audio context and nodes
    let audioContext = null;
    let mediaStream = null;
    let scriptProcessor = null;
    let dotNetReference = null;
    let isCapturing = false;

    // Playback queue for AI audio responses
    let playbackQueue = [];
    let isPlaying = false;
    // Track current playing source to stop immediately on interrupt
    let currentSource = null;
    let currentPlaybackContext = null;

    // Audio format matching Azure requirements: PCM16, 24kHz, mono
    const SAMPLE_RATE = 24000;

    /**
     * Starts microphone capture and audio processing.
     * @param {object} dotNetRef - Blazor component reference for callbacks
     */
    async function start(dotNetRef) {
        if (isCapturing) {
            console.warn('[VoiceRealtime] Already capturing');
            return;
        }

        console.log('[VoiceRealtime] Starting audio capture...');
        dotNetReference = dotNetRef;

        try {
            // Request microphone access
            mediaStream = await navigator.mediaDevices.getUserMedia({
                audio: {
                    sampleRate: SAMPLE_RATE,
                    channelCount: 1,
                    echoCancellation: true,
                    noiseSuppression: true
                }
            });

            // Create audio context at target sample rate
            audioContext = new AudioContext({ sampleRate: SAMPLE_RATE });
            const source = audioContext.createMediaStreamSource(mediaStream);

            // Use ScriptProcessorNode for audio processing
            // Note: This is deprecated but widely supported. 
            // TODO: Migrate to AudioWorklet for better performance.
            const bufferSize = 4096;
            scriptProcessor = audioContext.createScriptProcessor(bufferSize, 1, 1);

            scriptProcessor.onaudioprocess = async (event) => {
                if (!isCapturing || !dotNetReference) return;

                // Get raw audio data (Float32Array)
                const inputData = event.inputBuffer.getChannelData(0);

                // Convert to PCM16 (Int16)
                const pcm16 = floatTo16BitPCM(inputData);

                // Convert to Base64 for transmission
                const base64 = arrayBufferToBase64(pcm16.buffer);

                // Send to Blazor component
                try {
                    await dotNetReference.invokeMethodAsync('ReceiveAudioChunk', base64);
                } catch (err) {
                    console.error('[VoiceRealtime] Failed to send audio:', err);
                }
            };

            // Connect audio pipeline: source -> processor -> destination (required for processing to work)
            source.connect(scriptProcessor);
            scriptProcessor.connect(audioContext.destination);

            isCapturing = true;
            console.log('[VoiceRealtime] Audio capture started');

        } catch (err) {
            console.error('[VoiceRealtime] Failed to start capture:', err);
            await stop();
            throw err;
        }
    }

    /**
     * Stops microphone capture and cleans up resources.
     */
    async function stop() {
        console.log('[VoiceRealtime] Stopping audio capture...');
        isCapturing = false;

        // Disconnect and close script processor
        if (scriptProcessor) {
            scriptProcessor.disconnect();
            scriptProcessor = null;
        }

        // Stop all media tracks
        if (mediaStream) {
            mediaStream.getTracks().forEach(track => track.stop());
            mediaStream = null;
        }

        // Close audio context
        if (audioContext) {
            await audioContext.close();
            audioContext = null;
        }

        // Clear playback queue
        playbackQueue = [];
        isPlaying = false;

        dotNetReference = null;
        console.log('[VoiceRealtime] Audio capture stopped');
    }

    /**
     * Plays AI audio response.
     * Queues audio chunks and plays them sequentially.
     * @param {string} base64Audio - Base64 encoded PCM16 audio
     */
    function playAudio(base64Audio) {
        if (!base64Audio) return;

        // Decode Base64 to ArrayBuffer
        const pcm16 = base64ToArrayBuffer(base64Audio);
        playbackQueue.push(pcm16);

        // Start playback if not already playing
        if (!isPlaying) {
            processPlaybackQueue();
        }
    }

    /**
     * Clears playback queue and stops currently playing audio.
     * Called when user interrupts AI (input_audio_buffer.speech_started).
     */
    function clearPlayback() {
        playbackQueue = [];

        // Stop currently playing audio source immediately
        if (currentSource) {
            try {
                currentSource.stop();
            } catch (e) { /* Already stopped */ }
            currentSource = null;
        }

        // Close playback context to release resources
        if (currentPlaybackContext) {
            try {
                currentPlaybackContext.close();
            } catch (e) { /* Already closed */ }
            currentPlaybackContext = null;
        }

        isPlaying = false;
        console.log('[VoiceRealtime] Playback interrupted and cleared');
    }

    /**
     * Processes queued audio chunks for playback.
     * Tracks currentSource so clearPlayback can stop it immediately.
     */
    async function processPlaybackQueue() {
        if (playbackQueue.length === 0) {
            isPlaying = false;
            return;
        }

        isPlaying = true;
        const pcm16 = playbackQueue.shift();

        try {
            // Create audio context for playback - track for interruption
            currentPlaybackContext = new AudioContext({ sampleRate: SAMPLE_RATE });

            // Convert PCM16 to Float32 for Web Audio API
            const float32 = pcm16ToFloat32(new Int16Array(pcm16));

            // Create audio buffer
            const audioBuffer = currentPlaybackContext.createBuffer(1, float32.length, SAMPLE_RATE);
            audioBuffer.copyToChannel(float32, 0);

            // Create source and play - track for interruption
            currentSource = currentPlaybackContext.createBufferSource();
            currentSource.buffer = audioBuffer;
            currentSource.connect(currentPlaybackContext.destination);

            currentSource.onended = () => {
                // Only cleanup if not already interrupted
                if (currentPlaybackContext) {
                    try { currentPlaybackContext.close(); } catch (e) { }
                }
                currentSource = null;
                currentPlaybackContext = null;
                processPlaybackQueue(); // Play next chunk
            };

            currentSource.start();
        } catch (err) {
            console.error('[VoiceRealtime] Playback error:', err);
            currentSource = null;
            currentPlaybackContext = null;
            processPlaybackQueue(); // Try next chunk
        }
    }

    // ============================================
    // Utility functions for audio format conversion
    // ============================================

    /**
     * Converts Float32Array (Web Audio) to Int16Array (PCM16).
     * PCM16 range: -32768 to 32767
     */
    function floatTo16BitPCM(float32Array) {
        const int16Array = new Int16Array(float32Array.length);
        for (let i = 0; i < float32Array.length; i++) {
            // Clamp to [-1, 1] and scale to Int16 range
            const s = Math.max(-1, Math.min(1, float32Array[i]));
            int16Array[i] = s < 0 ? s * 0x8000 : s * 0x7FFF;
        }
        return int16Array;
    }

    /**
     * Converts Int16Array (PCM16) to Float32Array (Web Audio).
     */
    function pcm16ToFloat32(int16Array) {
        const float32Array = new Float32Array(int16Array.length);
        for (let i = 0; i < int16Array.length; i++) {
            float32Array[i] = int16Array[i] / 0x8000;
        }
        return float32Array;
    }

    /**
     * Converts ArrayBuffer to Base64 string.
     */
    function arrayBufferToBase64(buffer) {
        const bytes = new Uint8Array(buffer);
        let binary = '';
        for (let i = 0; i < bytes.byteLength; i++) {
            binary += String.fromCharCode(bytes[i]);
        }
        return btoa(binary);
    }

    /**
     * Converts Base64 string to ArrayBuffer.
     */
    function base64ToArrayBuffer(base64) {
        const binary = atob(base64);
        const bytes = new Uint8Array(binary.length);
        for (let i = 0; i < binary.length; i++) {
            bytes[i] = binary.charCodeAt(i);
        }
        return bytes.buffer;
    }

    /**
     * Scrolls an element to its bottom.
     * Used for auto-scrolling transcript container when new messages arrive.
     * @param {HTMLElement} element - DOM element to scroll
     */
    function scrollToBottom(element) {
        if (element) {
            element.scrollTop = element.scrollHeight;
        }
    }

    /**
     * Toggles microphone mute state.
     * @param {boolean} isMuted - True to mute, false to unmute
     */
    function muteMicrophone(isMuted) {
        if (mediaStream) {
            mediaStream.getAudioTracks().forEach(track => {
                track.enabled = !isMuted;
            });
            console.log(`[VoiceRealtime] Microphone ${isMuted ? 'muted' : 'unmuted'}`);
        }
    }

    // ============================================
    // Session History Persistence (sessionStorage)
    // Per Part 15: Voice Mode Session History
    // Data is lost when tab closes (user requirement)
    // ============================================

    const HISTORY_KEY = 'voiceMode_history';

    /**
     * Saves message history to sessionStorage.
     * Called after each new message to persist current state.
     * @param {Array} messages - Array of {id, text, isUser, isPending, time}
     */
    function saveHistory(messages) {
        try {
            sessionStorage.setItem(HISTORY_KEY, JSON.stringify(messages));
        } catch (e) {
            console.warn('[VoiceRealtime] Failed to save history:', e);
        }
    }

    /**
     * Loads message history from sessionStorage.
     * Called when entering voice mode to restore previous session state.
     * @returns {Array|null} - Array of messages or null if none/error
     */
    function loadHistory() {
        try {
            const saved = sessionStorage.getItem(HISTORY_KEY);
            return saved ? JSON.parse(saved) : null;
        } catch (e) {
            console.warn('[VoiceRealtime] Failed to load history:', e);
            return null;
        }
    }

    /**
     * Clears message history from sessionStorage.
     * Called when user explicitly starts a new session.
     */
    function clearHistory() {
        try {
            sessionStorage.removeItem(HISTORY_KEY);
        } catch (e) { /* Ignore */ }
    }

    // Public API
    return {
        start,
        stop,
        playAudio,
        clearPlayback,
        scrollToBottom,
        saveHistory,
        loadHistory,
        clearHistory,
        muteMicrophone
    };
})();
