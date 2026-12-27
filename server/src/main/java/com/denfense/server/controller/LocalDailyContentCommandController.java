package com.denfense.server.controller;

import com.denfense.server.auth.AccountAccess;
import com.denfense.server.dto.DailyContentDtos;
import com.denfense.server.service.DailyContentService;
import jakarta.validation.Valid;
import lombok.RequiredArgsConstructor;
import org.springframework.context.annotation.Profile;
import org.springframework.web.bind.annotation.*;

// Entry consumes a daily attempt. Keep writes local until a trusted result path exists.
@RestController
@RequiredArgsConstructor
@Profile("(local | dev) & !staging & !prod & !production")
@RequestMapping("/api/daily-contents")
public class LocalDailyContentCommandController {
    private final DailyContentService service;
    private final AccountAccess accounts;

    @PostMapping("/entries")
    public DailyContentDtos.RunResponse enter(@Valid @RequestBody DailyContentDtos.EnterRequest request) {
        accounts.username(request.username());
        return service.enter(request);
    }

    @PostMapping("/sweeps")
    public DailyContentDtos.RunResponse sweep(@Valid @RequestBody DailyContentDtos.SweepRequest request) {
        accounts.username(request.username());
        return service.sweep(request);
    }
}
