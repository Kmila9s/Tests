entity exec_fwait is
  port (y : out integer);
end entity;

architecture sim of exec_fwait is
  procedure pause is
  begin
    wait for 1 ns;
  end procedure;

  function f(x : integer) return integer is
  begin
    pause;
    return x + 1;
  end function;
begin
  process
  begin
    y <= f(1);
    wait;
  end process;
end architecture;
