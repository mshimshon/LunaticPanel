using System;

namespace LunaticPanel.Core.Abstraction.Mediator;

public interface IRequest<out TResponse> : IRequest { }
public interface IRequest { }
