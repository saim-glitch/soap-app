// Core Haptics bridge for Soap Studio.
// Called from IOSHapticsService (Assets/Scripts/Services/Haptics.cs).
// Needs CoreHaptics.framework and UIKit.framework (added by SoapProjectSetup's
// post build step). Core Haptics needs iOS 13 or later and an iPhone 8 or later;
// older devices fall back to UIKit feedback generators.

#import <Foundation/Foundation.h>
#import <UIKit/UIKit.h>
#import <CoreHaptics/CoreHaptics.h>

static CHHapticEngine *sEngine API_AVAILABLE(ios(13.0)) = nil;
static id<CHHapticAdvancedPatternPlayer> sContinuous API_AVAILABLE(ios(13.0)) = nil;
static BOOL sCoreHaptics = NO;
static BOOL sEngineRunning = NO;
static UIImpactFeedbackGenerator *sLight = nil;
static UIImpactFeedbackGenerator *sHeavy = nil;

static void SoapHaptics_StartEngine(void) API_AVAILABLE(ios(13.0))
{
    if (sEngine == nil || sEngineRunning) return;
    NSError *error = nil;
    [sEngine startAndReturnError:&error];
    sEngineRunning = (error == nil);
}

static void SoapHaptics_StopContinuous(void) API_AVAILABLE(ios(13.0))
{
    if (sContinuous != nil)
    {
        NSError *error = nil;
        [sContinuous stopAtTime:CHHapticTimeImmediate error:&error];
        sContinuous = nil;
    }
}

extern "C" {

bool SoapHaptics_Init(void)
{
    sLight = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleLight];
    sHeavy = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleHeavy];
    [sLight prepare];
    [sHeavy prepare];

    if (@available(iOS 13.0, *))
    {
        if (CHHapticEngine.capabilitiesForHardware.supportsHaptics)
        {
            NSError *error = nil;
            sEngine = [[CHHapticEngine alloc] initAndReturnError:&error];
            if (error == nil && sEngine != nil)
            {
                sEngine.playsHapticsOnly = YES;
                sEngine.autoShutdownEnabled = NO;
                sEngine.stoppedHandler = ^(CHHapticEngineStoppedReason reason) {
                    sEngineRunning = NO;
                    sContinuous = nil;
                };
                sEngine.resetHandler = ^{
                    sEngineRunning = NO;
                    sContinuous = nil;
                    SoapHaptics_StartEngine();
                };
                SoapHaptics_StartEngine();
                sCoreHaptics = sEngineRunning;
            }
        }
    }
    // UIKit generators work on every supported iPhone, so haptics are always "supported".
    return true;
}

void SoapHaptics_Tick(float intensity, float sharpness)
{
    if (@available(iOS 13.0, *))
    {
        if (sCoreHaptics)
        {
            SoapHaptics_StartEngine();
            if (!sEngineRunning) return;
            CHHapticEventParameter *i = [[CHHapticEventParameter alloc] initWithParameterID:CHHapticEventParameterIDHapticIntensity value:intensity];
            CHHapticEventParameter *s = [[CHHapticEventParameter alloc] initWithParameterID:CHHapticEventParameterIDHapticSharpness value:sharpness];
            CHHapticEvent *event = [[CHHapticEvent alloc] initWithEventType:CHHapticEventTypeHapticTransient parameters:@[i, s] relativeTime:0];
            NSError *error = nil;
            CHHapticPattern *pattern = [[CHHapticPattern alloc] initWithEvents:@[event] parameters:@[] error:&error];
            if (error != nil) return;
            id<CHHapticPatternPlayer> player = [sEngine createPlayerWithPattern:pattern error:&error];
            if (error != nil) return;
            [player startAtTime:CHHapticTimeImmediate error:&error];
            return;
        }
        [sLight impactOccurredWithIntensity:intensity];
        [sLight prepare];
        return;
    }
    [sLight impactOccurred];
    [sLight prepare];
}

void SoapHaptics_Continuous(float intensity, float sharpness)
{
    if (@available(iOS 13.0, *))
    {
        if (!sCoreHaptics) return;
        if (intensity <= 0.01f)
        {
            SoapHaptics_StopContinuous();
            return;
        }
        SoapHaptics_StartEngine();
        if (!sEngineRunning) return;
        NSError *error = nil;
        if (sContinuous == nil)
        {
            CHHapticEventParameter *i = [[CHHapticEventParameter alloc] initWithParameterID:CHHapticEventParameterIDHapticIntensity value:1.0f];
            CHHapticEventParameter *s = [[CHHapticEventParameter alloc] initWithParameterID:CHHapticEventParameterIDHapticSharpness value:sharpness];
            CHHapticEvent *event = [[CHHapticEvent alloc] initWithEventType:CHHapticEventTypeHapticContinuous parameters:@[i, s] relativeTime:0 duration:30.0];
            CHHapticPattern *pattern = [[CHHapticPattern alloc] initWithEvents:@[event] parameters:@[] error:&error];
            if (error != nil) return;
            sContinuous = [sEngine createAdvancedPlayerWithPattern:pattern error:&error];
            if (error != nil || sContinuous == nil) { sContinuous = nil; return; }
            sContinuous.loopEnabled = YES;
            [sContinuous startAtTime:CHHapticTimeImmediate error:&error];
            if (error != nil) { sContinuous = nil; return; }
        }
        CHHapticDynamicParameter *di = [[CHHapticDynamicParameter alloc] initWithParameterID:CHHapticDynamicParameterIDHapticIntensityControl value:intensity relativeTime:0];
        CHHapticDynamicParameter *ds = [[CHHapticDynamicParameter alloc] initWithParameterID:CHHapticDynamicParameterIDHapticSharpnessControl value:(sharpness - 0.5f) relativeTime:0];
        [sContinuous sendParameters:@[di, ds] atTime:CHHapticTimeImmediate error:&error];
    }
}

void SoapHaptics_Pulse(float intensity, float seconds)
{
    if (@available(iOS 13.0, *))
    {
        if (sCoreHaptics)
        {
            SoapHaptics_StartEngine();
            if (!sEngineRunning) return;
            CHHapticEventParameter *i = [[CHHapticEventParameter alloc] initWithParameterID:CHHapticEventParameterIDHapticIntensity value:intensity];
            CHHapticEventParameter *s = [[CHHapticEventParameter alloc] initWithParameterID:CHHapticEventParameterIDHapticSharpness value:0.35f];
            CHHapticEvent *thump = [[CHHapticEvent alloc] initWithEventType:CHHapticEventTypeHapticTransient parameters:@[i, s] relativeTime:0];
            CHHapticEvent *body = [[CHHapticEvent alloc] initWithEventType:CHHapticEventTypeHapticContinuous parameters:@[i, s] relativeTime:0 duration:seconds];
            NSError *error = nil;
            CHHapticPattern *pattern = [[CHHapticPattern alloc] initWithEvents:@[thump, body] parameters:@[] error:&error];
            if (error != nil) return;
            id<CHHapticPatternPlayer> player = [sEngine createPlayerWithPattern:pattern error:&error];
            if (error != nil) return;
            [player startAtTime:CHHapticTimeImmediate error:&error];
            return;
        }
    }
    [sHeavy impactOccurred];
    [sHeavy prepare];
}

void SoapHaptics_Stop(void)
{
    if (@available(iOS 13.0, *))
    {
        SoapHaptics_StopContinuous();
    }
}

} // extern "C"
